using System.Text.Json;
using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Invoices.Contracts;
using Ags.Finance.Modules.Preferences.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;
using Ags.Finance.Tests.Support;
using Ags.Finance.Web.Mcp;
using Ags.Finance.Web.Mcp.Protocol;
using Ags.Finance.Web.Mcp.Tools;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ags.Finance.Web.Tests;

public sealed class McpFinancialRegressionTests : IDisposable
{
    private readonly AppFactory _factory = new();
    private readonly DateOnly _today = DateOnly.FromDateTime(DateTime.Today);

    [Fact]
    public async Task CategoryAbsentInTheMostRecentWindowKeepsZeroForThatMonth()
    {
        await _factory.CreateUserAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var data = await CreateDataAsync(scope.ServiceProvider);
        var day = new DateOnly(_today.Year, _today.Month, 10).AddMonths(-1);
        await data.AddExpenseAsync(day.AddMonths(-2), 100m);

        var comparison = await QueryAsync("totais_por_categoria", new
        {
            fromDate = day,
            toDate = day,
            comparePreviousMonths = 2,
            kind = "expense",
        });

        var category = comparison.GetProperty("comparison").GetProperty("orderedByIncrease")[0];
        Assert.Equal(2, category.GetProperty("previousValuesCents").GetArrayLength());
        Assert.Equal(0, category.GetProperty("previousValuesCents")[0].GetInt32());
        Assert.Equal(10000, category.GetProperty("previousValuesCents")[1].GetInt32());
        Assert.Equal(5000, category.GetProperty("previousAverageCents").GetInt32());
    }

    [Fact]
    public async Task PurchaseSkipsAnInvoiceClosedBeforeItsCutoff()
    {
        await _factory.CreateUserAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var data = await CreateDataAsync(services);
        var cardId = await CreateCardAsync(services, data.AccountId);
        var purchase = new DateOnly(_today.Year, _today.Month, 10).AddMonths(1);
        var closed = ReferenceMonth.FromDate(purchase).AddMonths(1);
        var charge = await data.Entries.CreateAsync(new CreateEntryRequest(
            purchase, data.MerchantId, data.SubcategoryId, data.AccountId, new Money(200m), Month: closed, CardExternalId: cardId));
        Assert.True(charge.Succeeded, charge.Error);
        var result = await services.GetRequiredService<IInvoiceLifecycle>().CloseAsync(cardId, closed);
        Assert.True(result.Succeeded, result.Error);

        var month = McpInputValidator.FormatMonth(closed);
        var invoices = await QueryAsync("faturas", new { fromMonth = month, toMonth = month, cardId, hypotheticalPurchaseDate = purchase });

        var target = invoices.GetProperty("hypotheticalPurchaseTargets")[0];
        Assert.Equal(McpInputValidator.FormatMonth(closed.AddMonths(1)), target.GetProperty("suggestedReferenceMonth").GetString());
    }

    [Theory]
    [InlineData(RecurringInvoiceMode.SumOnDate, 0)]
    [InlineData(RecurringInvoiceMode.SumUpfront, 6000)]
    public async Task ForecastAffectsCurrentCardDebtAccordingToPreferences(RecurringInvoiceMode mode, int expectedCents)
    {
        await _factory.CreateUserAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var data = await CreateDataAsync(services);
        var cardId = await CreateCardAsync(services, data.AccountId);
        var future = _today.AddDays(1);
        var recurring = await data.Entries.CreateRecurringAsync(new CreateRecurringEntryRequest(
            new CreateEntryRequest(future, data.MerchantId, data.SubcategoryId, data.AccountId, new Money(60m), CardExternalId: cardId)));
        Assert.True(recurring.Succeeded, recurring.Error);
        var prefs = services.GetRequiredService<IPreferences>();
        var saved = await prefs.SaveAsync((await prefs.GetAsync()) with { RecurringInvoices = mode });
        Assert.True(saved.Succeeded);

        var reference = await services.GetRequiredService<IReferenceMonthCalculator>().CalculateAsync(future, cardId);
        var month = McpInputValidator.FormatMonth(reference.Month!.Value);
        var invoices = await QueryAsync("faturas", new { fromMonth = month, toMonth = month, cardId });
        var invoice = invoices.GetProperty("invoices")[0];
        Assert.Equal(0, invoice.GetProperty("launchedTotalCents").GetInt32());
        Assert.Equal(6000, invoice.GetProperty("forecastTotalCents").GetInt32());
        Assert.Equal(expectedCents, invoice.GetProperty("remainingBalanceCents").GetInt32());
        Assert.Equal(6000, invoice.GetProperty("projectedRemainingBalanceCents").GetInt32());

        var limits = await QueryAsync("limites_cartao", new { cardId });
        Assert.Equal(expectedCents, limits.GetProperty("cards")[0].GetProperty("usedCents").GetInt32());
    }

    private static async Task<Guid> CreateCardAsync(IServiceProvider services, Guid accountId)
    {
        var accounts = services.GetRequiredService<IAccountCatalog>();
        var card = await accounts.SaveCreditCardAsync(new SaveCreditCardRequest(
            null, accountId, "Cartão Exemplo", CardBrand.Visa, new Money(5000m), 28, 5, true, "violet"));
        Assert.True(card.Succeeded, card.Error);
        return card.ExternalId!.Value;
    }

    private async Task<JsonElement> QueryAsync(string name, object arguments)
    {
        var connectionString = _factory.Services.GetRequiredService<IConfiguration>()["ConnectionStrings:Finance"]!;
        await using var role = await McpReadOnlyTestRole.CreateAsync(connectionString);
        var options = new McpOptions { ReadOnlyConnectionString = role.ConnectionString };
        await using var readOnly = new McpReadOnlyScopeFactory(options, TimeProvider.System);
        IMcpTool tool = name switch
        {
            "totais_por_categoria" => new TotaisPorCategoriaTool(readOnly, options, TimeProvider.System),
            "faturas" => new FaturasTool(readOnly, options, TimeProvider.System),
            "limites_cartao" => new LimitesCartaoTool(readOnly, options, TimeProvider.System),
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        };
        var connection = new McpAuthenticatedConnection(
            Guid.CreateVersion7(), "Conferência financeira", 1, DateTimeOffset.UtcNow.AddDays(1),
            new HashSet<string>(StringComparer.Ordinal) { tool.PermissionKey });
        var args = JsonSerializer.SerializeToElement(arguments).EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
        var result = await tool.ExecuteAsync(new McpToolExecutionContext(connection, args, _factory.Services), CancellationToken.None);
        var json = Assert.IsType<ModelContextProtocol.Protocol.TextContentBlock>(Assert.Single(result.Content)).Text;
        Assert.False(result.IsError, json);
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("data").Clone();
    }

    private async Task<FinancialData> CreateDataAsync(IServiceProvider services)
    {
        var accounts = services.GetRequiredService<IAccountCatalog>();
        var classes = services.GetRequiredService<IClassificationCatalog>();
        var merchants = services.GetRequiredService<IMerchantCatalog>();
        var bank = await accounts.CreateBankAsync("Banco Exemplo");
        var account = await accounts.SaveAccountAsync(new SaveAccountRequest(
            null, bank.ExternalId!.Value, "Conta Teste", AccountKind.Checking, "violet", new Money(4400m), _today.AddYears(-1)));
        var category = await classes.SaveCategoryAsync(null, "Moradia", CategoryKind.Expense);
        var subcategory = await classes.SaveSubcategoryAsync(null, category.ExternalId!.Value, "Aluguel");
        var merchant = await merchants.SaveAsync(null, "Despesa de teste", subcategory.ExternalId!.Value);
        return new FinancialData(services.GetRequiredService<IEntryCatalog>(), account.ExternalId!.Value, merchant.ExternalId!.Value, subcategory.ExternalId.Value);
    }

    private sealed record FinancialData(IEntryCatalog Entries, Guid AccountId, Guid MerchantId, Guid SubcategoryId)
    {
        public async Task AddExpenseAsync(DateOnly date, decimal amount, bool paid = false)
        {
            var entry = await Entries.CreateAsync(new CreateEntryRequest(date, MerchantId, SubcategoryId, AccountId, new Money(amount), IsPaid: paid));
            Assert.True(entry.Succeeded, entry.Error);
        }
    }

    public void Dispose()
    {
        _factory.Dispose();
    }
}
