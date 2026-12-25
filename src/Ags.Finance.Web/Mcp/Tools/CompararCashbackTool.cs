using System.Text.Json;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Invoices.Contracts;
using Ags.Finance.Web.Mcp.Protocol;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp.Tools;

/// <summary>Ferramenta MCP `comparar_cashback` (#214): compara cashback recebido e taxa efetiva ponderada por cartão e banco.</summary>
internal sealed class CompararCashbackTool(
    IMcpReadOnlyScopeFactory readOnlyScopeFactory,
    McpOptions options,
    TimeProvider clock) : IMcpTool
{
    private static readonly HashSet<string> s_allowedKeys = new(StringComparer.Ordinal)
    {
        "fromMonth", "toMonth", "bankId", "cardId",
    };

    private static readonly JsonElement s_inputSchema = McpJson.ParseSchema("""
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["fromMonth", "toMonth"],
          "properties": {
            "fromMonth": { "type": "string", "description": "Mês inicial de referência da fatura (YYYY-MM)" },
            "toMonth": { "type": "string", "description": "Mês final de referência da fatura (YYYY-MM)" },
            "bankId": { "type": "string", "format": "uuid" },
            "cardId": { "type": "string", "format": "uuid" }
          }
        }
        """);

    public string Name => McpPermissions.CompararCashback;
    public string PermissionKey => McpPermissions.CompararCashback;
    public string Title => "Comparação de cashback por banco e cartão";
    public string Description => "Compara cashback previsto, a receber e recebido confirmado por cartão e consolidado por banco (pela instituição do cartão), informando líder em reais e líder em taxa efetiva ponderada, sem expor compras individuais.";
    public JsonElement InputSchema => s_inputSchema;
    public JsonElement? OutputSchema => null;

    public async Task<CallToolResult> ExecuteAsync(McpToolExecutionContext context, CancellationToken cancellationToken)
    {
        var unknown = McpInputValidator.RejectUnknownParameters(context.Arguments, s_allowedKeys);
        if (unknown is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", unknown); }

        var (fromMonth, e1) = McpInputValidator.ReadOptionalMonth(context.Arguments, "fromMonth");
        if (e1 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e1); }
        var (toMonth, e2) = McpInputValidator.ReadOptionalMonth(context.Arguments, "toMonth");
        if (e2 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e2); }
        if (fromMonth is null || toMonth is null)
        {
            return McpToolDispatcher.CreateErrorResult("invalid_parameters", "Informe 'fromMonth' e 'toMonth' (YYYY-MM).");
        }

        var (rangeErr, hint) = McpInputValidator.ValidateMonthRange(fromMonth.Value, toMonth.Value, options.MaxMonthsPerRange);
        if (rangeErr is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", rangeErr, hint); }

        var (bankId, e3) = McpInputValidator.ReadOptionalGuid(context.Arguments, "bankId");
        if (e3 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e3); }
        var (cardId, e4) = McpInputValidator.ReadOptionalGuid(context.Arguments, "cardId");
        if (e4 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e4); }

        await using var scope = readOnlyScopeFactory.CreateScope();
        var invoicesApi = scope.ServiceProvider.GetRequiredService<IInvoicesReadQueries>();

        var rows = await invoicesApi.GetCashbackInvoicesAsync(fromMonth.Value, toMonth.Value, bankId, cardId, cancellationToken);

        var byCard = rows
            .GroupBy(r => (r.CardExternalId, r.CardName, r.IsCardActive, r.BankExternalId, r.BankName, r.CurrentCardCashbackPercent))
            .Select(g => SummarizeGroup(g.Key.CardExternalId, g.Key.CardName, g.Key.IsCardActive, g.Key.BankExternalId, g.Key.BankName, g.Key.CurrentCardCashbackPercent, g))
            .OrderByDescending(c => c.ConfirmedReceivedCents)
            .ToArray();

        var byBank = rows
            .GroupBy(r => (BankId: r.BankExternalId, BankName: r.BankName ?? "Instituição indisponível"))
            .Select(g => SummarizeBank(g.Key.BankId, g.Key.BankName, g))
            .OrderByDescending(b => b.ConfirmedReceivedCents)
            .ToArray();

        var rankedAmount = byBank.Where(b => b.ConfirmedInvoiceCount > 0).OrderByDescending(b => b.ConfirmedReceivedCents).ToList();
        var amountLeader = rankedAmount.Count == 0
            ? null
            : new
            {
                bankId = rankedAmount[0].BankId,
                bankName = rankedAmount[0].BankName,
                confirmedReceivedCents = rankedAmount[0].ConfirmedReceivedCents,
                isTie = rankedAmount.Count > 1 && rankedAmount[1].ConfirmedReceivedCents == rankedAmount[0].ConfirmedReceivedCents,
            };

        var rankedRate = byBank
            .Where(b => b.EffectiveRatePercent is not null)
            .OrderByDescending(b => b.EffectiveRatePercent!.Value)
            .ToList();
        var rateLeader = rankedRate.Count == 0
            ? null
            : new
            {
                bankId = rankedRate[0].BankId,
                bankName = rankedRate[0].BankName,
                effectiveRatePercent = rankedRate[0].EffectiveRatePercent!.Value,
                confirmedReceivedCents = rankedRate[0].ConfirmedReceivedCents,
                confirmedPurchasesBaseCents = rankedRate[0].ConfirmedPurchasesBaseCents,
                isTie = rankedRate.Count > 1 && rankedRate[1].EffectiveRatePercent == rankedRate[0].EffectiveRatePercent,
            };

        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var envelope = new McpResponseEnvelope<object>(
            McpJson.DefaultSchemaVersion,
            Name,
            McpJson.DefaultCurrency,
            McpJson.DefaultTimezone,
            today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            "invoice_reference",
            rows.Any(r => r.CashbackStatus != CashbackStatus.Received) ? McpProjectionStatus.IncludesProjected : McpProjectionStatus.RegisteredOnly,
            new
            {
                fromMonth = McpInputValidator.FormatMonth(fromMonth.Value),
                toMonth = McpInputValidator.FormatMonth(toMonth.Value),
                bankId,
                cardId,
            },
            null,
            new
            {
                note = "Taxa efetiva ponderada = soma recebida confirmada / soma das compras das respectivas faturas confirmadas (incluindo confirmação R$ 0,00). Previsões são identificadas separadamente como estimativas.",
                leaderByAmount = amountLeader,
                leaderByEffectiveRate = rateLeader,
                byBank,
                byCard,
            });

        return McpJson.BuildToolResult(envelope, options.MaxResponseBytes);
    }

    private static CardCashbackSummary SummarizeGroup(
        Guid cardId,
        string cardName,
        bool isCardActive,
        Guid? bankId,
        string? bankName,
        decimal? currentPercent,
        IEnumerable<ReadOnlyCashbackInvoice> items)
    {
        var list = items.ToList();
        var confirmed = list.Where(i => i.CashbackStatus == CashbackStatus.Received).ToList();
        var confirmedBase = confirmed.Sum(i => McpInputValidator.ToCents(i.PurchasesBase));
        var confirmedReceived = confirmed.Sum(i => McpInputValidator.ToCents(i.ConfirmedReceived ?? default));
        var confirmedExpected = confirmed.Sum(i => McpInputValidator.ToCents(i.RecordedExpected ?? i.ExpectedCashback));
        var toReceiveEstimate = list.Where(i => i.CashbackStatus == CashbackStatus.ToReceive).Sum(i => McpInputValidator.ToCents(i.ExpectedCashback));
        var expectedEstimate = list.Where(i => i.CashbackStatus == CashbackStatus.Expected).Sum(i => McpInputValidator.ToCents(i.ExpectedCashback));
        decimal? rate = confirmedBase > 0 ? Math.Round(confirmedReceived * 100m / confirmedBase, 4, MidpointRounding.AwayFromZero) : null;

        return new CardCashbackSummary(
            cardId,
            cardName,
            isCardActive,
            bankId,
            bankName ?? "Instituição indisponível",
            currentPercent,
            list.Sum(i => McpInputValidator.ToCents(i.PurchasesBase)),
            confirmedBase,
            confirmedReceived,
            confirmedReceived - confirmedExpected,
            toReceiveEstimate,
            expectedEstimate,
            confirmed.Count,
            list.Count - confirmed.Count,
            rate,
            confirmedBase == 0 ? "Sem base válida de compras confirmadas no período." : null);
    }

    private static BankCashbackSummary SummarizeBank(
        Guid? bankId,
        string bankName,
        IEnumerable<ReadOnlyCashbackInvoice> items)
    {
        var list = items.ToList();
        var confirmed = list.Where(i => i.CashbackStatus == CashbackStatus.Received).ToList();
        var confirmedBase = confirmed.Sum(i => McpInputValidator.ToCents(i.PurchasesBase));
        var confirmedReceived = confirmed.Sum(i => McpInputValidator.ToCents(i.ConfirmedReceived ?? default));
        var confirmedExpected = confirmed.Sum(i => McpInputValidator.ToCents(i.RecordedExpected ?? i.ExpectedCashback));
        var toReceiveEstimate = list.Where(i => i.CashbackStatus == CashbackStatus.ToReceive).Sum(i => McpInputValidator.ToCents(i.ExpectedCashback));
        var expectedEstimate = list.Where(i => i.CashbackStatus == CashbackStatus.Expected).Sum(i => McpInputValidator.ToCents(i.ExpectedCashback));
        decimal? rate = confirmedBase > 0 ? Math.Round(confirmedReceived * 100m / confirmedBase, 4, MidpointRounding.AwayFromZero) : null;

        return new BankCashbackSummary(
            bankId,
            bankName,
            list.Sum(i => McpInputValidator.ToCents(i.PurchasesBase)),
            confirmedBase,
            confirmedReceived,
            confirmedReceived - confirmedExpected,
            toReceiveEstimate,
            expectedEstimate,
            confirmed.Count,
            list.Count - confirmed.Count,
            rate,
            bankId is null ? "Vínculo de instituição indisponível." : confirmedBase == 0 ? "Sem base válida de compras confirmadas." : null);
    }

    private sealed record CardCashbackSummary(
        Guid CardId,
        string CardName,
        bool IsCardActive,
        Guid? BankId,
        string BankName,
        decimal? CurrentRegisteredCashbackPercent,
        long TotalPurchasesBaseCents,
        long ConfirmedPurchasesBaseCents,
        long ConfirmedReceivedCents,
        long ConfirmedVsExpectedDiffCents,
        long ToReceiveEstimateCents,
        long ExpectedEstimateCents,
        int ConfirmedInvoiceCount,
        int UnconfirmedInvoiceCount,
        decimal? EffectiveRatePercent,
        string? CoverageNote);

    private sealed record BankCashbackSummary(
        Guid? BankId,
        string BankName,
        long TotalPurchasesBaseCents,
        long ConfirmedPurchasesBaseCents,
        long ConfirmedReceivedCents,
        long ConfirmedVsExpectedDiffCents,
        long ToReceiveEstimateCents,
        long ExpectedEstimateCents,
        int ConfirmedInvoiceCount,
        int UnconfirmedInvoiceCount,
        decimal? EffectiveRatePercent,
        string? CoverageNote);
}
