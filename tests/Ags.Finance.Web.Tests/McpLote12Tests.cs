using System.Text.Json;
using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Reimbursements.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;
using Ags.Finance.Tests.Support;
using Ags.Finance.Web.Mcp;
using Microsoft.Extensions.DependencyInjection;

namespace Ags.Finance.Web.Tests;

/// <summary>Teste básico de validação do Lote 12 (catálogo das 10 ferramentas MCP + execução somente leitura).</summary>
public sealed class McpLote12Tests : IDisposable
{
    private readonly AppFactory _factory = new();

    [Fact]
    public void CatalogPublishesAllTenToolsWithExplicitPermissionsAndFiltersByConnection()
    {
        var catalog = _factory.Services.GetRequiredService<McpToolCatalog>();
        Assert.Equal(10, catalog.All.Count);
        Assert.Equal(McpPermissions.All.Count, catalog.GetPublishedPermissions().Count);

        var partialConn = new McpAuthenticatedConnection(
            Guid.CreateVersion7(),
            "Somente Resumo",
            1,
            DateTimeOffset.UtcNow.AddDays(30),
            new HashSet<string> { McpPermissions.ResumoPeriodo });

        var visible = catalog.GetAuthorizedProtocolTools(partialConn);
        var single = Assert.Single(visible);
        Assert.Equal(McpPermissions.ResumoPeriodo, single.Name);
        Assert.True(single.Annotations?.ReadOnlyHint);
        Assert.Null(catalog.FindAuthorizedTool(McpPermissions.Lancamentos, partialConn));
    }

    [Fact]
    public async Task AllTenToolsExecuteOverIsolatedReadOnlyRoleWithoutMutatingDatabase()
    {
        await _factory.CreateUserAsync();

        Guid accountId;
        Guid cardId;
        Guid personId;
        var today = DateOnly.FromDateTime(DateTime.Now);
        var currentMonth = ReferenceMonth.FromDate(today);
        var monthStr = $"{currentMonth.Year:D4}-{currentMonth.Month:D2}";

        // Popula base fictícia mínima usando os contratos do app.
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var accounts = scope.ServiceProvider.GetRequiredService<IAccountCatalog>();
            var classifications = scope.ServiceProvider.GetRequiredService<IClassificationCatalog>();
            var merchants = scope.ServiceProvider.GetRequiredService<IMerchantCatalog>();
            var entries = scope.ServiceProvider.GetRequiredService<IEntryCatalog>();
            var people = scope.ServiceProvider.GetRequiredService<IPersonCatalog>();

            var bank = await accounts.CreateBankAsync("Banco Galáctico");
            var acc = await accounts.SaveAccountAsync(new SaveAccountRequest(
                null,
                bank.ExternalId!.Value,
                "Conta Corrente",
                AccountKind.Checking,
                "violet",
                new Money(3000m),
                today.AddDays(-10)));
            accountId = acc.ExternalId!.Value;

            var card = await accounts.SaveCreditCardAsync(new SaveCreditCardRequest(
                null,
                accountId,
                "Cartão Estelar",
                CardBrand.Visa,
                new Money(5000m),
                20,
                5,
                true,
                "violet",
                Cashback: new CardCashback(1.5m, false)));
            cardId = card.ExternalId!.Value;

            var expCat = await classifications.SaveCategoryAsync(null, "Alimentação", CategoryKind.Expense);
            var expSub = await classifications.SaveSubcategoryAsync(null, expCat.ExternalId!.Value, "Mercado");
            var incCat = await classifications.SaveCategoryAsync(null, "Salário", CategoryKind.Income);
            var incSub = await classifications.SaveSubcategoryAsync(null, incCat.ExternalId!.Value, "Mensal");

            var mMarket = await merchants.SaveAsync(null, "Mercado Central", expSub.ExternalId!.Value);
            var mSalary = await merchants.SaveAsync(null, "Empresa Fictícia", incSub.ExternalId!.Value);

            var person = await people.SaveAsync(null, "Pessoa Fictícia", 50m);
            personId = person.ExternalId!.Value;

            // Receita em conta (R$ 3.000,00) + despesa em conta (R$ 120,00) + compra no cartão compartilhada (R$ 200,00).
            Assert.True((await entries.CreateAsync(new CreateEntryRequest(today, mSalary.ExternalId!.Value, incSub.ExternalId!.Value, accountId, new Money(3000m)))).Succeeded);
            Assert.True((await entries.CreateAsync(new CreateEntryRequest(today, mMarket.ExternalId!.Value, expSub.ExternalId!.Value, accountId, new Money(120m)))).Succeeded);
            Assert.True((await entries.CreateAsync(new CreateEntryRequest(
                today,
                mMarket.ExternalId!.Value,
                expSub.ExternalId!.Value,
                accountId,
                new Money(200m),
                CardExternalId: cardId,
                Reimbursement: new EntryReimbursement(personId, 50m)))).Succeeded);
        }

        // Cria papel PostgreSQL somente leitura real e executa todas as 10 ferramentas contra ele.
        var adminCs = _factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["ConnectionStrings:Finance"]!;
        await using var roRole = await McpReadOnlyTestRole.CreateAsync(adminCs);

        var mcpOptions = new McpOptions { ReadOnlyConnectionString = roRole.ConnectionString };
        await using var roScopeFactory = new McpReadOnlyScopeFactory(mcpOptions, TimeProvider.System);
        var catalog = _factory.Services.GetRequiredService<McpToolCatalog>();
        var allPermissionsConn = new McpAuthenticatedConnection(
            Guid.CreateVersion7(),
            "Teste Completo",
            1,
            DateTimeOffset.UtcNow.AddDays(30),
            McpPermissions.All.Select(p => p.Key).ToHashSet(StringComparer.Ordinal));

        var fromDateStr = today.AddDays(-5).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var toDateStr = today.AddDays(5).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var horizonStr = today.AddDays(30).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        var toolCalls = new (string Name, Dictionary<string, JsonElement> Args)[]
        {
            (McpPermissions.Lancamentos, ParseArgs($$"""{"temporalBasis":"purchase_date","fromDate":"{{fromDateStr}}","toDate":"{{toDateStr}}"}""")),
            (McpPermissions.ResumoPeriodo, ParseArgs($$"""{"temporalBasis":"purchase_date","fromDate":"{{fromDateStr}}","toDate":"{{toDateStr}}"}""")),
            (McpPermissions.TotaisPorCategoria, ParseArgs($$"""{"temporalBasis":"purchase_date","fromDate":"{{fromDateStr}}","toDate":"{{toDateStr}}"}""")),
            (McpPermissions.Saldos, ParseArgs("""{}""")),
            (McpPermissions.ExtratoCaixa, ParseArgs($$"""{"fromDate":"{{fromDateStr}}","toDate":"{{horizonStr}}"}""")),
            (McpPermissions.Faturas, ParseArgs($$"""{"fromMonth":"{{monthStr}}","toMonth":"{{monthStr}}"}""")),
            (McpPermissions.LimitesCartao, ParseArgs("""{}""")),
            (McpPermissions.ProjetarCaixa, ParseArgs($$"""{"horizonDate":"{{horizonStr}}","floorCents":50000}""")),
            (McpPermissions.GastosCompartilhados, ParseArgs($$"""{"fromMonth":"{{monthStr}}","toMonth":"{{monthStr}}"}""")),
            (McpPermissions.CompararCashback, ParseArgs($$"""{"fromMonth":"{{monthStr}}","toMonth":"{{monthStr}}"}""")),
        };

        var roFactoryField = typeof(McpToolCatalog);
        _ = roFactoryField;

        // Instancia cada ferramenta com o escopo somente leitura real do teste e executa.
        var cursorCodec = new Ags.Finance.Web.Mcp.Protocol.McpCursorCodec();
        IMcpTool[] tools =
        [
            new Ags.Finance.Web.Mcp.Tools.LancamentosTool(roScopeFactory, cursorCodec, mcpOptions, TimeProvider.System),
            new Ags.Finance.Web.Mcp.Tools.ResumoPeriodoTool(roScopeFactory, mcpOptions, TimeProvider.System),
            new Ags.Finance.Web.Mcp.Tools.TotaisPorCategoriaTool(roScopeFactory, mcpOptions, TimeProvider.System),
            new Ags.Finance.Web.Mcp.Tools.SaldosTool(roScopeFactory, mcpOptions, TimeProvider.System),
            new Ags.Finance.Web.Mcp.Tools.ExtratoCaixaTool(roScopeFactory, cursorCodec, mcpOptions, TimeProvider.System),
            new Ags.Finance.Web.Mcp.Tools.FaturasTool(roScopeFactory, mcpOptions, TimeProvider.System),
            new Ags.Finance.Web.Mcp.Tools.LimitesCartaoTool(roScopeFactory, mcpOptions, TimeProvider.System),
            new Ags.Finance.Web.Mcp.Tools.ProjetarCaixaTool(roScopeFactory, mcpOptions, TimeProvider.System),
            new Ags.Finance.Web.Mcp.Tools.GastosCompartilhadosTool(roScopeFactory, mcpOptions, TimeProvider.System),
            new Ags.Finance.Web.Mcp.Tools.CompararCashbackTool(roScopeFactory, mcpOptions, TimeProvider.System),
        ];

        var toolsByName = tools.ToDictionary(t => t.Name);
        foreach (var (name, args) in toolCalls)
        {
            var result = await toolsByName[name].ExecuteAsync(
                new McpToolExecutionContext(allPermissionsConn, args, _factory.Services),
                CancellationToken.None);

            Assert.NotEqual(true, result.IsError);
            var text = Assert.IsType<ModelContextProtocol.Protocol.TextContentBlock>(Assert.Single(result.Content)).Text;
            Assert.Contains($"\"tool\":\"{name}\"", text, StringComparison.Ordinal);
            Assert.Contains("\"currency\":\"BRL\"", text, StringComparison.Ordinal);
        }

        // Valida números reais no resumo_periodo: receita 300000, despesa 32000 (120+200), líquido 268000.
        var summaryRes = await toolsByName[McpPermissions.ResumoPeriodo].ExecuteAsync(
            new McpToolExecutionContext(allPermissionsConn, toolCalls[1].Args, _factory.Services),
            CancellationToken.None);
        var summaryJson = ((ModelContextProtocol.Protocol.TextContentBlock)summaryRes.Content[0]).Text;
        Assert.Contains("\"totalIncomeCents\":300000", summaryJson, StringComparison.Ordinal);
        Assert.Contains("\"totalExpensesCents\":32000", summaryJson, StringComparison.Ordinal);
        Assert.Contains("\"netResultCents\":268000", summaryJson, StringComparison.Ordinal);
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
