using System.Text.Json;
using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Invoices.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;
using Ags.Finance.Web.Mcp.Protocol;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp.Tools;

/// <summary>Ferramenta MCP `extrato_caixa` (#200): fluxo de caixa efetivado e previsto por conta sem expor compras individuais de cartão.</summary>
internal sealed class ExtratoCaixaTool(
    IMcpReadOnlyScopeFactory readOnlyScopeFactory,
    McpCursorCodec cursorCodec,
    McpOptions options,
    TimeProvider clock) : IMcpTool
{
    private static readonly HashSet<string> s_allowedKeys = new(StringComparer.Ordinal)
    {
        "fromDate", "toDate", "accountId", "status", "pageSize", "cursor",
    };

    private static readonly JsonElement s_inputSchema = McpJson.ParseSchema("""
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["fromDate", "toDate"],
          "properties": {
            "fromDate": { "type": "string" },
            "toDate": { "type": "string" },
            "accountId": { "type": "string", "format": "uuid" },
            "status": { "type": "string", "enum": ["all", "effective", "pending", "projected"] },
            "pageSize": { "type": "integer", "minimum": 1, "maximum": 200 },
            "cursor": { "type": "string" }
          }
        }
        """);

    public string Name => McpPermissions.ExtratoCaixa;
    public string PermissionKey => McpPermissions.ExtratoCaixa;
    public string Title => "Extrato de caixa efetivado e previsto";
    public string Description => "Consulta entradas, saídas, transferências, ajustes de saldo, débitos de fatura e compromissos de cartão por vencimento, sem expor compras individuais da fatura.";
    public JsonElement InputSchema => s_inputSchema;
    public JsonElement? OutputSchema => null;

    public async Task<CallToolResult> ExecuteAsync(McpToolExecutionContext context, CancellationToken cancellationToken)
    {
        var unknown = McpInputValidator.RejectUnknownParameters(context.Arguments, s_allowedKeys);
        if (unknown is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", unknown); }

        var (fromDate, e1) = McpInputValidator.ReadOptionalDate(context.Arguments, "fromDate");
        if (e1 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e1); }
        var (toDate, e2) = McpInputValidator.ReadOptionalDate(context.Arguments, "toDate");
        if (e2 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e2); }
        if (fromDate is null || toDate is null)
        {
            return McpToolDispatcher.CreateErrorResult("invalid_parameters", "Informe 'fromDate' e 'toDate' (YYYY-MM-DD).");
        }

        var (rangeErr, hint) = McpInputValidator.ValidateDateRange(fromDate.Value, toDate.Value, options.MaxMonthsPerRange);
        if (rangeErr is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", rangeErr, hint); }

        var (accountId, e3) = McpInputValidator.ReadOptionalGuid(context.Arguments, "accountId");
        if (e3 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e3); }
        var (statusRaw, e4) = McpInputValidator.ReadOptionalString(context.Arguments, "status");
        if (e4 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e4); }
        var statusFilter = statusRaw?.ToLowerInvariant() ?? "all";
        if (statusFilter is not ("all" or "effective" or "pending" or "projected"))
        {
            return McpToolDispatcher.CreateErrorResult("invalid_parameters", "O parâmetro 'status' deve ser 'all', 'effective', 'pending' ou 'projected'.");
        }

        var (pageSize, pageErr) = McpInputValidator.ReadPageSize(context.Arguments);
        if (pageErr is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", pageErr); }
        var (cursorRaw, cursorErr) = McpInputValidator.ReadOptionalString(context.Arguments, "cursor");
        if (cursorErr is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", cursorErr); }

        var filtersEcho = new { fromDate = fromDate.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), toDate = toDate.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), accountId, status = statusFilter };
        var fingerprint = JsonSerializer.Serialize(filtersEcho, McpJson.SerializerOptions);
        var offset = 0;
        if (cursorRaw is not null
            && !cursorCodec.TryDecode(cursorRaw, context.Connection.ExternalId, context.Connection.Version, Name, fingerprint, out offset))
        {
            return McpToolDispatcher.CreateErrorResult("invalid_cursor", "Cursor inválido para os filtros atuais.");
        }

        await using var scope = readOnlyScopeFactory.CreateScope();
        var accountsApi = scope.ServiceProvider.GetRequiredService<IAccountsReadQueries>();
        var transactions = scope.ServiceProvider.GetRequiredService<ITransactionsReadQueries>();
        var invoicesApi = scope.ServiceProvider.GetRequiredService<IInvoicesReadQueries>();

        var accountsById = (await accountsApi.GetAccountsAsync(false, cancellationToken)).ToDictionary(a => a.ExternalId);
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        var items = new List<CashFlowItem>();

        // 1. Lançamentos fora do cartão (efetivados, pendentes e recorrências projetadas).
        var entriesRes = await transactions.GetEntriesWithProjectedRecurrencesAsync(fromDate, toDate, null, null, cancellationToken);
        foreach (var item in entriesRes.Entries)
        {
            var e = item.Entry;
            if (e.CardExternalId is not null) { continue; }
            if (accountId is { } aid && e.AccountExternalId != aid) { continue; }

            var effectiveDate = e.IsEffective && e.EffectiveDate is { } ed ? ed : e.Date;
            if (effectiveDate < fromDate.Value || effectiveDate > toDate.Value) { continue; }

            var st = item.IsProjected ? "projected" : e.IsEffective ? "effective" : "pending";
            items.Add(new CashFlowItem(
                effectiveDate,
                e.AccountExternalId,
                accountsById.GetValueOrDefault(e.AccountExternalId)?.Name,
                McpInputValidator.ToCents(e.Amount),
                e.Kind == CategoryKind.Income ? "income" : "expense",
                st,
                e.IsEffective && effectiveDate <= today,
                item.IsProjected ? null : e.ExternalId,
                null,
                false,
                st == "pending" && effectiveDate < today));
        }

        // 2. Movimentos confirmados de conta (transferências, ajustes de saldo e débitos de fatura).
        var movements = await transactions.GetConfirmedMovementsAsync(accountId, cancellationToken);
        foreach (var mov in movements)
        {
            if (mov.Date < fromDate.Value || mov.Date > toDate.Value) { continue; }
            var type = mov.Kind switch
            {
                AccountMovementKind.Transfer => "transfer",
                AccountMovementKind.BalanceAdjustment => "balance_adjustment",
                AccountMovementKind.InvoicePayment => "invoice_payment",
                _ => "movement",
            };

            items.Add(new CashFlowItem(
                mov.Date,
                mov.AccountExternalId,
                accountsById.GetValueOrDefault(mov.AccountExternalId)?.Name,
                McpInputValidator.ToCents(mov.Amount),
                type,
                "effective",
                mov.Date <= today,
                mov.ExternalId,
                mov.OperationExternalId,
                false,
                false));
        }

        // 3. Transferências recorrentes pendentes ou projetadas.
        var transfersRes = await transactions.GetProjectedRecurringTransfersAsync(fromDate.Value, toDate.Value, cancellationToken);
        foreach (var tr in transfersRes.Occurrences.Where(t => !t.IsConfirmed))
        {
            var st = tr.IsProjected ? "projected" : "pending";
            if (accountId is null || tr.SourceAccountExternalId == accountId.Value)
            {
                items.Add(new CashFlowItem(
                    tr.Date,
                    tr.SourceAccountExternalId,
                    accountsById.GetValueOrDefault(tr.SourceAccountExternalId)?.Name,
                    -McpInputValidator.ToCents(tr.Amount),
                    "transfer",
                    st,
                    false,
                    tr.OccurrenceExternalId,
                    tr.SeriesExternalId,
                    false,
                    st == "pending" && tr.Date < today));
            }

            if (accountId is null || tr.DestinationAccountExternalId == accountId.Value)
            {
                items.Add(new CashFlowItem(
                    tr.Date,
                    tr.DestinationAccountExternalId,
                    accountsById.GetValueOrDefault(tr.DestinationAccountExternalId)?.Name,
                    McpInputValidator.ToCents(tr.Amount),
                    "transfer",
                    st,
                    false,
                    tr.OccurrenceExternalId,
                    tr.SeriesExternalId,
                    false,
                    st == "pending" && tr.Date < today));
            }
        }

        // 4. Compromissos remanescentes de faturas de cartão por vencimento (sem expor compras individuais).
        var fromMonth = ReferenceMonth.FromDate(fromDate.Value).AddMonths(-1);
        var toMonth = ReferenceMonth.FromDate(toDate.Value).AddMonths(1);
        var invoicesRes = await invoicesApi.GetInvoicesAsync(fromMonth, toMonth, null, cancellationToken);
        foreach (var inv in invoicesRes.Invoices)
        {
            if (inv.Status == InvoiceStatus.Paid) { continue; }
            if (inv.DueDate < fromDate.Value || inv.DueDate > toDate.Value) { continue; }
            if (accountId is { } aid && inv.SuggestedAccountExternalId != aid) { continue; }

            var remainingCents = McpInputValidator.ToCents(inv.ProjectedRemainingBalance);
            if (remainingCents <= 0) { continue; }

            items.Add(new CashFlowItem(
                inv.DueDate,
                inv.SuggestedAccountExternalId,
                accountsById.GetValueOrDefault(inv.SuggestedAccountExternalId)?.Name,
                -remainingCents,
                "card_invoice_obligation",
                inv.IsProjectedInvoice ? "projected" : "pending",
                false,
                inv.CardExternalId,
                null,
                true,
                inv.DueDate < today));
        }

        var filtered = items
            .Where(i => statusFilter == "all" || i.Status == statusFilter)
            .OrderBy(i => i.Date)
            .ThenBy(i => i.Type, StringComparer.Ordinal)
            .ToArray();

        long inflows = 0, outflows = 0, transfersNet = 0, adjustmentsNet = 0;
        foreach (var item in filtered)
        {
            if (item.Type == "transfer")
            {
                transfersNet += item.AmountCents;
            }
            else if (item.Type == "balance_adjustment")
            {
                adjustmentsNet += item.AmountCents;
            }
            else if (item.AmountCents >= 0)
            {
                inflows += item.AmountCents;
            }
            else
            {
                outflows += -item.AmountCents;
            }
        }

        var page = filtered.Skip(offset).Take(pageSize).ToArray();
        var hasMore = offset + page.Length < filtered.Length;
        var nextCursor = hasMore
            ? cursorCodec.Encode(context.Connection.ExternalId, context.Connection.Version, Name, fingerprint, offset + page.Length)
            : null;

        var projectionStatus = !entriesRes.ProjectionComplete || !invoicesRes.ProjectionComplete
            ? McpProjectionStatus.IncompleteProjection
            : filtered.Any(i => i.Status == "projected")
                ? McpProjectionStatus.IncludesProjected
                : McpProjectionStatus.RegisteredOnly;

        var envelope = new McpResponseEnvelope<object>(
            McpJson.DefaultSchemaVersion,
            Name,
            McpJson.DefaultCurrency,
            McpJson.DefaultTimezone,
            today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            "cash_date",
            projectionStatus,
            filtersEcho,
            new McpPagination(pageSize, page.Length, filtered.Length, hasMore, nextCursor),
            new
            {
                inflowsCents = inflows,
                outflowsCents = outflows,
                netOperationalVariationCents = inflows - outflows,
                transfersNetCents = transfersNet,
                balanceAdjustmentsNetCents = adjustmentsNet,
                items = page.Select(i => new
                {
                    date = i.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                    accountId = i.AccountId,
                    accountName = i.AccountName,
                    isSuggestedAccount = i.IsSuggestedAccount,
                    amountCents = i.AmountCents,
                    type = i.Type,
                    status = i.Status,
                    alreadyInCutoffBalance = i.AlreadyInCutoffBalance,
                    isOverdue = i.IsOverdue,
                    referenceId = i.ReferenceId,
                    operationLinkId = i.OperationLinkId,
                }),
            });

        return McpJson.BuildToolResult(envelope, options.MaxResponseBytes);
    }

    private sealed record CashFlowItem(
        DateOnly Date,
        Guid AccountId,
        string? AccountName,
        long AmountCents,
        string Type,
        string Status,
        bool AlreadyInCutoffBalance,
        Guid? ReferenceId,
        Guid? OperationLinkId,
        bool IsSuggestedAccount,
        bool IsOverdue);
}
