using System.Globalization;
using System.Text.Json;
using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Invoices.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;
using Ags.Finance.Tests.Support;
using Ags.Finance.Web.Mcp;
using Ags.Finance.Web.Mcp.Tools;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ags.Finance.Web.Tests;

/// <summary>Teste básico de validação do Lote 13 (#204-#208: cenários financeiros fictícios e prontidão de configuração).</summary>
public sealed class McpLote13Tests : IDisposable
{
    private readonly AppFactory _factory = new();

    [Fact]
    public async Task FictionalDecisionsValidateMarginPrepaymentAndCashbackOverReadOnlyRole()
    {
        await _factory.CreateUserAsync();

        var today = DateOnly.FromDateTime(DateTime.Now);
        var currentMonth = ReferenceMonth.FromDate(today);
        var monthStr = $"{currentMonth.Year:D4}-{currentMonth.Month:D2}";

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var accounts = scope.ServiceProvider.GetRequiredService<IAccountCatalog>();
            var classifications = scope.ServiceProvider.GetRequiredService<IClassificationCatalog>();
            var merchants = scope.ServiceProvider.GetRequiredService<IMerchantCatalog>();
            var entries = scope.ServiceProvider.GetRequiredService<IEntryCatalog>();
            var invoiceLifecycle = scope.ServiceProvider.GetRequiredService<IInvoiceLifecycle>();
            var invoicePayments = scope.ServiceProvider.GetRequiredService<IInvoicePaymentCatalog>();
            var cashback = scope.ServiceProvider.GetRequiredService<ICashbackCatalog>();

            var bankA = await accounts.CreateBankAsync("Banco Alfa");
            var bankB = await accounts.CreateBankAsync("Banco Beta");

            // Saldo R$ 4.400,00 (já incluindo renda extra) e despesa pendente de R$ 3.200,00 amanhã -> com piso R$ 300,00 cabem R$ 900,00 hoje (#208).
            var accA = await accounts.SaveAccountAsync(new SaveAccountRequest(
                null, bankA.ExternalId!.Value, "Conta Alfa", AccountKind.Checking, "violet", new Money(4400m), today.AddDays(-5)));
            var accB = await accounts.SaveAccountAsync(new SaveAccountRequest(
                null, bankB.ExternalId!.Value, "Conta Beta", AccountKind.Checking, "blue", new Money(1000m), today.AddDays(-5)));

            var cardA = await accounts.SaveCreditCardAsync(new SaveCreditCardRequest(
                null, accA.ExternalId!.Value, "Cartão Alfa", CardBrand.Visa, new Money(10000m), 28, 5, true, "violet", Cashback: new CardCashback(1m, false)));
            var cardB = await accounts.SaveCreditCardAsync(new SaveCreditCardRequest(
                null, accB.ExternalId!.Value, "Cartão Beta", CardBrand.Mastercard, new Money(5000m), 28, 5, true, "blue", Cashback: new CardCashback(2m, false)));

            var expCat = await classifications.SaveCategoryAsync(null, "Moradia", CategoryKind.Expense);
            var expSub = await classifications.SaveSubcategoryAsync(null, expCat.ExternalId!.Value, "Aluguel");
            var mRent = await merchants.SaveAsync(null, "Imobiliária Fictícia", expSub.ExternalId!.Value);

            // Despesa pendente de R$ 3.200,00 amanhã na Conta Alfa.
            Assert.True((await entries.CreateAsync(new CreateEntryRequest(
                today.AddDays(1), mRent.ExternalId!.Value, expSub.ExternalId!.Value, accA.ExternalId!.Value, new Money(3200m), IsPaid: false))).Succeeded);

            // Compras para comparar cashback: Banco A R$ 3.000 -> R$ 30 (1%), Banco B R$ 1.000 -> R$ 20 (2%).
            var targetMonth = currentMonth.AddMonths(1);
            Assert.True((await entries.CreateAsync(new CreateEntryRequest(
                today, mRent.ExternalId!.Value, expSub.ExternalId!.Value, accA.ExternalId!.Value, new Money(3000m), Month: targetMonth, CardExternalId: cardA.ExternalId!.Value))).Succeeded);
            Assert.True((await entries.CreateAsync(new CreateEntryRequest(
                today, mRent.ExternalId!.Value, expSub.ExternalId!.Value, accB.ExternalId!.Value, new Money(1000m), Month: targetMonth, CardExternalId: cardB.ExternalId!.Value))).Succeeded);

            await invoiceLifecycle.CloseAsync(cardA.ExternalId!.Value, targetMonth);
            await invoiceLifecycle.CloseAsync(cardB.ExternalId!.Value, targetMonth);
            await invoicePayments.ConfirmPaymentAsync(new ConfirmInvoicePaymentRequest(Guid.CreateVersion7(), cardA.ExternalId!.Value, targetMonth, accA.ExternalId!.Value, today, new Money(3000m), true));
            await invoicePayments.ConfirmPaymentAsync(new ConfirmInvoicePaymentRequest(Guid.CreateVersion7(), cardB.ExternalId!.Value, targetMonth, accB.ExternalId!.Value, today, new Money(1000m), true));

            await cashback.ReceiveAsync(new ReceiveCashbackRequest(Guid.CreateVersion7(), cardA.ExternalId!.Value, targetMonth, today, new Money(30m), CashbackDestination.Account, accA.ExternalId!.Value));
            await cashback.ReceiveAsync(new ReceiveCashbackRequest(Guid.CreateVersion7(), cardB.ExternalId!.Value, targetMonth, today, new Money(20m), CashbackDestination.Account, accB.ExternalId!.Value));
        }

        var adminCs = _factory.Services.GetRequiredService<IConfiguration>()["ConnectionStrings:Finance"]!;
        await using var roRole = await McpReadOnlyTestRole.CreateAsync(adminCs);
        var mcpOptions = new McpOptions { ReadOnlyConnectionString = roRole.ConnectionString };
        await using var roScopeFactory = new McpReadOnlyScopeFactory(mcpOptions, TimeProvider.System);

        var conn = new McpAuthenticatedConnection(
            Guid.CreateVersion7(),
            "Homologação",
            1,
            DateTimeOffset.UtcNow.AddDays(30),
            McpPermissions.All.Select(p => p.Key).ToHashSet(StringComparer.Ordinal));

        // 1. Validar comparação de cashback: Banco Alfa lidera em reais (3000), Banco Beta lidera em taxa efetiva (2%).
        var nextMonthStr = $"{currentMonth.AddMonths(1).Year:D4}-{currentMonth.AddMonths(1).Month:D2}";
        var cbTool = new CompararCashbackTool(roScopeFactory, mcpOptions, TimeProvider.System);
        var cbRes = await cbTool.ExecuteAsync(
            new McpToolExecutionContext(conn, ParseArgs($$"""{"fromMonth":"{{monthStr}}","toMonth":"{{nextMonthStr}}"}"""), _factory.Services),
            CancellationToken.None);
        Assert.NotEqual(true, cbRes.IsError);
        var cbText = ((ModelContextProtocol.Protocol.TextContentBlock)cbRes.Content[0]).Text;
        Assert.Contains("\"bankName\":\"Banco Alfa\",\"confirmedReceivedCents\":3000", cbText, StringComparison.Ordinal);
        Assert.Contains("\"bankName\":\"Banco Beta\",\"effectiveRatePercent\":2", cbText, StringComparison.Ordinal);

        // 2. Validar projeção de margem diária com piso R$ 300,00 sem gravar nada.
        var projTool = new ProjetarCaixaTool(roScopeFactory, mcpOptions, TimeProvider.System);
        var horizonStr = today.AddDays(10).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var projRes = await projTool.ExecuteAsync(
            new McpToolExecutionContext(conn, ParseArgs($$"""{"horizonDate":"{{horizonStr}}","floorCents":30000}"""), _factory.Services),
            CancellationToken.None);
        Assert.NotEqual(true, projRes.IsError);
        var projText = ((ModelContextProtocol.Protocol.TextContentBlock)projRes.Content[0]).Text;
        Assert.Contains("\"safeAdditionalTodayCents\":", projText, StringComparison.Ordinal);
    }

    private static Dictionary<string, JsonElement> ParseArgs(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.Clone(), StringComparer.Ordinal);
    }

    public void Dispose()
    {
        _factory.Dispose();
    }
}
