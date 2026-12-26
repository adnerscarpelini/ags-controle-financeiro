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

    private static async Task<Guid> CreateCardAsync(IServiceProvider services, Guid accountId, string name = "Cartão Exemplo")
    {
        var accounts = services.GetRequiredService<IAccountCatalog>();
        var card = await accounts.SaveCreditCardAsync(new SaveCreditCardRequest(
            null, accountId, name, CardBrand.Visa, new Money(5000m), 28, 5, true, "violet"));
        Assert.True(card.Succeeded, card.Error);
        return card.ExternalId!.Value;
    }

    [Fact]
    public async Task InvoicePrepaymentMatchesTheDailyMinimumAfterAnActualPayment()
    {
        await _factory.CreateUserAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var data = await CreateDataAsync(services);
        var cardId = await CreateCardAsync(services, data.AccountId);
        var month = ReferenceMonth.FromDate(_today).AddMonths(1);
        var charge = await data.Entries.CreateAsync(new CreateEntryRequest(
            month.AddMonths(-1).FirstDay, data.MerchantId, data.SubcategoryId, data.AccountId, new Money(2000m), Month: month, CardExternalId: cardId));
        Assert.True(charge.Succeeded, charge.Error);
        var due = new DateOnly(month.Year, month.Month, 5);
        var horizonDate = due.AddDays(2);
        var simulation = await QueryAsync("projetar_caixa", new
        {
            horizonDate,
            invoicePrepaymentCents = 50000,
            invoicePrepaymentDueDate = due,
        });

        var closed = await services.GetRequiredService<IInvoiceLifecycle>().CloseAsync(cardId, month);
        Assert.True(closed.Succeeded, closed.Error);
        var payment = await services.GetRequiredService<IInvoicePaymentCatalog>().ConfirmPaymentAsync(
            new ConfirmInvoicePaymentRequest(Guid.CreateVersion7(), cardId, month, data.AccountId, _today, new Money(500m), false));
        Assert.True(payment.Succeeded);
        var actual = await QueryAsync("projetar_caixa", new { horizonDate });

        Assert.Equal(390000, actual.GetProperty("openingEffectiveBalanceCents").GetInt32());
        Assert.Equal(240000, actual.GetProperty("endBalanceCents").GetInt32());
        Assert.Equal(240000, simulation.GetProperty("endBalanceCents").GetInt32());
        Assert.Equal(actual.GetProperty("lowestBalanceCents").GetInt32(), simulation.GetProperty("lowestBalanceCents").GetInt32());
        Assert.Equal(150000, simulation.GetProperty("timeline")[1].GetProperty("outflowsCents").GetInt32());
        Assert.Equal(0, simulation.GetProperty("timeline")[1].GetProperty("inflowsCents").GetInt32());
    }

    [Fact]
    public async Task PrepaymentRequiresAnOutstandingInvoiceWithinTheHorizon()
    {
        await _factory.CreateUserAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        await CreateDataAsync(scope.ServiceProvider);
        var horizonDate = _today.AddDays(7);

        var result = await QueryAsync("projetar_caixa", new
        {
            horizonDate,
            invoicePrepaymentCents = 50000,
            invoicePrepaymentDueDate = horizonDate,
        }, expectError: true);
        Assert.Equal("invalid_parameters", result.GetProperty("error").GetString());
    }

    [Fact]
    public async Task PrepaymentWithSharedDueDateRequiresTheCardAndCannotExceedItsOwnBalance()
    {
        await _factory.CreateUserAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var data = await CreateDataAsync(services);
        var first = await CreateCardAsync(services, data.AccountId);
        var second = await CreateCardAsync(services, data.AccountId, "Segundo Cartão");
        var cycle = ReferenceMonth.FromDate(_today);
        var due = cycle.AddMonths(1).FirstDay.AddDays(4);
        foreach (var card in new[] { first, second })
        {
            var charge = await data.Entries.CreateAsync(new CreateEntryRequest(
                cycle.FirstDay, data.MerchantId, data.SubcategoryId, data.AccountId, new Money(200m), CardExternalId: card));
            Assert.True(charge.Succeeded, charge.Error);
        }

        var ambiguous = await QueryAsync("projetar_caixa", new
        {
            horizonDate = due,
            invoicePrepaymentCents = 10000,
            invoicePrepaymentDueDate = due,
        }, expectError: true);
        Assert.Contains("invoicePrepaymentCardId", ambiguous.GetProperty("message").GetString(), StringComparison.Ordinal);

        var excessive = await QueryAsync("projetar_caixa", new
        {
            horizonDate = due,
            invoicePrepaymentCents = 20001,
            invoicePrepaymentDueDate = due,
            invoicePrepaymentCardId = first,
        }, expectError: true);
        Assert.Equal("invalid_parameters", excessive.GetProperty("error").GetString());

        var valid = await QueryAsync("projetar_caixa", new
        {
            horizonDate = due,
            invoicePrepaymentCents = 20000,
            invoicePrepaymentDueDate = due,
            invoicePrepaymentCardId = first,
        });
        Assert.Equal(400000, valid.GetProperty("lowestBalanceCents").GetInt32());
        Assert.Equal(20000, valid.GetProperty("timeline")[1].GetProperty("outflowsCents").GetInt32());
    }

    [Fact]
    public async Task OverdueInvoiceAndPendingExpenseRemainDueAtTheCutoff()
    {
        await _factory.CreateUserAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var data = await CreateDataAsync(services);
        var cardId = await CreateCardAsync(services, data.AccountId);
        var oldDate = _today.AddMonths(-8);
        var month = ReferenceMonth.FromDate(oldDate).AddMonths(1);
        var lifecycle = services.GetRequiredService<IInvoiceLifecycle>();
        var closed = await lifecycle.CloseAsync(cardId, month);
        Assert.True(closed.Succeeded, closed.Error);
        var reopened = await lifecycle.ReopenAsync(cardId, month);
        Assert.True(reopened.Succeeded, reopened.Error);
        await data.AddExpenseAsync(oldDate, 40m);
        var charge = await data.Entries.CreateAsync(new CreateEntryRequest(
            oldDate, data.MerchantId, data.SubcategoryId, data.AccountId, new Money(200m), Month: month, CardExternalId: cardId, UseSelectedInvoice: true));
        Assert.True(charge.Succeeded, charge.Error);

        var projection = await QueryAsync("projetar_caixa", new { horizonDate = _today });
        Assert.Equal(24000, projection.GetProperty("overduePendingOutflowsCents").GetInt32());
        Assert.Equal(416000, projection.GetProperty("endBalanceCents").GetInt32());
    }

    [Fact]
    public async Task OnlyExplicitScenarioCountsPendingIncomeTowardsTheMargin()
    {
        await _factory.CreateUserAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var data = await CreateDataAsync(services);
        var classes = services.GetRequiredService<IClassificationCatalog>();
        var income = await classes.SaveCategoryAsync(null, "Renda", CategoryKind.Income);
        var salary = await classes.SaveSubcategoryAsync(null, income.ExternalId!.Value, "Salário");
        var payer = await services.GetRequiredService<IMerchantCatalog>().SaveAsync(null, "Empresa Teste", salary.ExternalId!.Value);
        var pending = await data.Entries.CreateAsync(new CreateEntryRequest(
            _today.AddDays(1), payer.ExternalId!.Value, salary.ExternalId.Value, data.AccountId, new Money(2800m), IsPaid: false));
        Assert.True(pending.Succeeded, pending.Error);
        var horizonDate = _today.AddDays(2);
        await data.AddExpenseAsync(horizonDate, 5000m);

        var baseline = await QueryAsync("projetar_caixa", new { horizonDate, floorCents = 30000 });
        Assert.Equal(0, baseline.GetProperty("safeAdditionalTodayCents").GetInt32());
        Assert.Equal(90000, baseline.GetProperty("deficitToPreserveFloorCents").GetInt32());
        var optimistic = await QueryAsync("projetar_caixa", new { horizonDate, floorCents = 30000, includeUncertainInflows = true });
        Assert.Equal(190000, optimistic.GetProperty("safeAdditionalTodayCents").GetInt32());
    }

    [Fact]
    public async Task FutureEffectiveExpenseIsDeductedExactlyOnce()
    {
        await _factory.CreateUserAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var data = await CreateDataAsync(scope.ServiceProvider);
        await data.AddExpenseAsync(_today, 100m, paid: true);
        await data.AddExpenseAsync(_today.AddDays(1), 500m, paid: true);

        var projection = await QueryAsync("projetar_caixa", new { horizonDate = _today.AddDays(2) });
        Assert.Equal(430000, projection.GetProperty("openingEffectiveBalanceCents").GetInt32());
        Assert.Equal(380000, projection.GetProperty("endBalanceCents").GetInt32());
    }

    private async Task<JsonElement> QueryAsync(string name, object arguments, bool expectError = false)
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
            "projetar_caixa" => new ProjetarCaixaTool(readOnly, options, TimeProvider.System),
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        };
        var connection = new McpAuthenticatedConnection(
            Guid.CreateVersion7(), "Conferência financeira", 1, DateTimeOffset.UtcNow.AddDays(1),
            new HashSet<string>(StringComparer.Ordinal) { tool.PermissionKey });
        var args = JsonSerializer.SerializeToElement(arguments).EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
        var result = await tool.ExecuteAsync(new McpToolExecutionContext(connection, args, _factory.Services), CancellationToken.None);
        var json = Assert.IsType<ModelContextProtocol.Protocol.TextContentBlock>(Assert.Single(result.Content)).Text;
        Assert.True(result.IsError.GetValueOrDefault() == expectError, json);
        using var document = JsonDocument.Parse(json);
        return expectError ? document.RootElement.Clone() : document.RootElement.GetProperty("data").Clone();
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
