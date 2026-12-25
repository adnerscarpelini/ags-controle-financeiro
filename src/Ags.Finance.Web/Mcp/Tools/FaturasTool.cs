using System.Text.Json;
using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Invoices.Contracts;
using Ags.Finance.SharedKernel;
using Ags.Finance.Web.Mcp.Protocol;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp.Tools;

/// <summary>Ferramenta MCP `faturas` (#210): faturas por cartão com datas, valor em aberto e compromissos futuros sem compras individuais.</summary>
internal sealed class FaturasTool(
    IMcpReadOnlyScopeFactory readOnlyScopeFactory,
    McpOptions options,
    TimeProvider clock) : IMcpTool
{
    private static readonly HashSet<string> s_allowedKeys = new(StringComparer.Ordinal)
    {
        "fromMonth", "toMonth", "cardId", "hypotheticalPurchaseDate",
    };

    private static readonly JsonElement s_inputSchema = McpJson.ParseSchema("""
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["fromMonth", "toMonth"],
          "properties": {
            "fromMonth": { "type": "string", "description": "Mês inicial de referência (YYYY-MM)" },
            "toMonth": { "type": "string", "description": "Mês final de referência (YYYY-MM)" },
            "cardId": { "type": "string", "format": "uuid" },
            "hypotheticalPurchaseDate": { "type": "string", "description": "Data hipotética de compra (YYYY-MM-DD) para identificar em qual fatura ela cairia" }
          }
        }
        """);

    public string Name => McpPermissions.Faturas;
    public string PermissionKey => McpPermissions.Faturas;
    public string Title => "Faturas dos cartões";
    public string Description => "Consulta faturas por cartão e período de referência com fechamento, vencimento, situação, valor lançado, parcelas, previsões, pagamentos, abatimentos e saldo restante, sem listar compras individuais.";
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

        var (cardId, e3) = McpInputValidator.ReadOptionalGuid(context.Arguments, "cardId");
        if (e3 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e3); }
        var (hypotheticalDate, e4) = McpInputValidator.ReadOptionalDate(context.Arguments, "hypotheticalPurchaseDate");
        if (e4 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e4); }

        await using var scope = readOnlyScopeFactory.CreateScope();
        var invoicesApi = scope.ServiceProvider.GetRequiredService<IInvoicesReadQueries>();
        var accountsApi = scope.ServiceProvider.GetRequiredService<IAccountsReadQueries>();

        var result = await invoicesApi.GetInvoicesAsync(fromMonth, toMonth, cardId, cancellationToken);
        if (result.Error is not null && result.Invoices.Count == 0)
        {
            return McpToolDispatcher.CreateErrorResult("query_error", result.Error);
        }

        var accountsById = (await accountsApi.GetAccountsAsync(false, cancellationToken)).ToDictionary(a => a.ExternalId, a => a.Name);
        var cards = (await accountsApi.GetCreditCardsAsync(false, cancellationToken))
            .Where(c => cardId is null || c.ExternalId == cardId.Value)
            .ToList();

        var purchaseSuggestions = new List<object>();
        if (hypotheticalDate is { } pDate)
        {
            foreach (var card in cards)
            {
                var suggestion = await accountsApi.CalculateReferenceMonthAsync(pDate, card.ExternalId, cancellationToken);
                if (suggestion.Month is { } suggestedMonth)
                {
                    var dueDay = Math.Min(card.DueDay, DateTime.DaysInMonth(suggestedMonth.Year, suggestedMonth.Month));
                    purchaseSuggestions.Add(new
                    {
                        cardId = card.ExternalId,
                        cardName = card.Name,
                        purchaseDate = pDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                        includesClosingDay = card.IncludesClosingDay,
                        closingDay = card.ClosingDay,
                        suggestedReferenceMonth = McpInputValidator.FormatMonth(suggestedMonth),
                        estimatedDueDate = new DateOnly(suggestedMonth.Year, suggestedMonth.Month, dueDay).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                    });
                }
            }
        }

        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var projectionStatus = !result.ProjectionComplete
            ? McpProjectionStatus.IncompleteProjection
            : result.Invoices.Any(i => i.IsProjectedInvoice || !i.ForecastTotal.IsZero)
                ? McpProjectionStatus.IncludesProjected
                : McpProjectionStatus.RegisteredOnly;

        var envelope = new McpResponseEnvelope<object>(
            McpJson.DefaultSchemaVersion,
            Name,
            McpJson.DefaultCurrency,
            McpJson.DefaultTimezone,
            today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            "invoice_reference",
            projectionStatus,
            new
            {
                fromMonth = McpInputValidator.FormatMonth(fromMonth.Value),
                toMonth = McpInputValidator.FormatMonth(toMonth.Value),
                cardId,
                hypotheticalPurchaseDate = hypotheticalDate?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            },
            null,
            new
            {
                totalRemainingOpenCents = result.Invoices
                    .Where(i => i.Status != InvoiceStatus.Paid && i.RemainingBalance.Amount > 0)
                    .Sum(i => McpInputValidator.ToCents(i.RemainingBalance)),
                totalProjectedRemainingOpenCents = result.Invoices
                    .Where(i => i.Status != InvoiceStatus.Paid && i.ProjectedRemainingBalance.Amount > 0)
                    .Sum(i => McpInputValidator.ToCents(i.ProjectedRemainingBalance)),
                hypotheticalPurchaseTargets = purchaseSuggestions,
                invoices = result.Invoices.Select(inv => new
                {
                    cardId = inv.CardExternalId,
                    cardName = inv.CardName,
                    isCardActive = inv.IsCardActive,
                    bankName = inv.BankName,
                    suggestedAccountId = inv.SuggestedAccountExternalId,
                    suggestedAccountName = accountsById.GetValueOrDefault(inv.SuggestedAccountExternalId),
                    referenceMonth = McpInputValidator.FormatMonth(inv.Month),
                    status = inv.Status.ToString().ToLowerInvariant(),
                    isProjectedInvoice = inv.IsProjectedInvoice,
                    closingDate = inv.ClosingDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                    dueDate = inv.DueDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                    launchedTotalCents = McpInputValidator.ToCents(inv.LaunchedTotal),
                    installmentsTotalCents = McpInputValidator.ToCents(inv.InstallmentsTotal),
                    forecastTotalCents = McpInputValidator.ToCents(inv.ForecastTotal),
                    projectedTotalCents = McpInputValidator.ToCents(inv.ProjectedTotal),
                    paymentsTotalCents = McpInputValidator.ToCents(inv.PaymentsTotal),
                    discountsTotalCents = McpInputValidator.ToCents(inv.DiscountsTotal),
                    cashbackAppliedTotalCents = McpInputValidator.ToCents(inv.CashbackAppliedTotal),
                    remainingBalanceCents = McpInputValidator.ToCents(inv.RemainingBalance),
                    projectedRemainingBalanceCents = McpInputValidator.ToCents(inv.ProjectedRemainingBalance),
                }),
            });

        return McpJson.BuildToolResult(envelope, options.MaxResponseBytes);
    }
}
