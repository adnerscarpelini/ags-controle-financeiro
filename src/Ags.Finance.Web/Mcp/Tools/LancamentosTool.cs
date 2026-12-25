using System.Text.Json;
using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.Web.Mcp.Protocol;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp.Tools;

/// <summary>Ferramenta MCP `lancamentos` (#189): extrato paginado de receitas e despesas por período.</summary>
internal sealed class LancamentosTool(
    IMcpReadOnlyScopeFactory readOnlyScopeFactory,
    McpCursorCodec cursorCodec,
    McpOptions options,
    TimeProvider clock) : IMcpTool
{
    private static readonly HashSet<string> s_allowedKeys = new(StringComparer.Ordinal)
    {
        "temporalBasis", "fromDate", "toDate", "fromMonth", "toMonth",
        "kind", "categoryId", "subcategoryId", "categoryPath",
        "accountId", "cardId", "paymentMedium", "isEffective",
        "recurrence", "origin", "text", "pageSize", "cursor",
    };

    private static readonly JsonElement s_inputSchema = McpJson.ParseSchema("""
        {
          "type": "object",
          "additionalProperties": false,
          "properties": {
            "temporalBasis": { "type": "string", "enum": ["purchase_date", "invoice_reference"] },
            "fromDate": { "type": "string", "description": "Data inicial inclusiva (YYYY-MM-DD) para purchase_date" },
            "toDate": { "type": "string", "description": "Data final inclusiva (YYYY-MM-DD) para purchase_date" },
            "fromMonth": { "type": "string", "description": "Mês inicial inclusivo (YYYY-MM) para invoice_reference" },
            "toMonth": { "type": "string", "description": "Mês final inclusivo (YYYY-MM) para invoice_reference" },
            "kind": { "type": "string", "enum": ["income", "expense"] },
            "categoryId": { "type": "string", "format": "uuid" },
            "subcategoryId": { "type": "string", "format": "uuid" },
            "categoryPath": { "type": "string", "description": "Categoria ou 'Categoria / Subcategoria'" },
            "accountId": { "type": "string", "format": "uuid" },
            "cardId": { "type": "string", "format": "uuid" },
            "paymentMedium": { "type": "string", "enum": ["all", "card", "non_card"] },
            "isEffective": { "type": "boolean" },
            "recurrence": { "type": "string", "enum": ["all", "fixed", "non_fixed"] },
            "origin": { "type": "string", "enum": ["single", "installment", "repetition", "recurring_registered", "recurring_projected", "invoice_adjustment"] },
            "text": { "type": "string" },
            "pageSize": { "type": "integer", "minimum": 1, "maximum": 200 },
            "cursor": { "type": "string" }
          }
        }
        """);

    public string Name => McpPermissions.Lancamentos;
    public string PermissionKey => McpPermissions.Lancamentos;
    public string Title => "Extrato de lançamentos";
    public string Description => "Consulta receitas e despesas por período (por data da compra ou mês de referência da fatura), com filtros de fixos, categoria, conta e cartão, omitindo notas livres, pessoas e finais de cartão.";
    public JsonElement InputSchema => s_inputSchema;
    public JsonElement? OutputSchema => null;

    public async Task<CallToolResult> ExecuteAsync(McpToolExecutionContext context, CancellationToken cancellationToken)
    {
        var (parsed, err, hint) = AnalyticalFilterParser.Parse(context.Arguments, options, allowText: true, s_allowedKeys);
        if (parsed is null)
        {
            return McpToolDispatcher.CreateErrorResult("invalid_parameters", err!, hint);
        }

        var (pageSize, pageErr) = McpInputValidator.ReadPageSize(context.Arguments);
        if (pageErr is not null)
        {
            return McpToolDispatcher.CreateErrorResult("invalid_parameters", pageErr);
        }

        var (cursorRaw, cursorErr) = McpInputValidator.ReadOptionalString(context.Arguments, "cursor");
        if (cursorErr is not null)
        {
            return McpToolDispatcher.CreateErrorResult("invalid_parameters", cursorErr);
        }

        var offset = 0;
        if (cursorRaw is not null)
        {
            if (!cursorCodec.TryDecode(cursorRaw, context.Connection.ExternalId, context.Connection.Version, Name, parsed.FilterFingerprint, out offset))
            {
                return McpToolDispatcher.CreateErrorResult("invalid_cursor", "Cursor de paginação inválido ou expirado para os filtros atuais.");
            }
        }

        await using var scope = readOnlyScopeFactory.CreateScope();
        var transactions = scope.ServiceProvider.GetRequiredService<ITransactionsReadQueries>();
        var accounts = scope.ServiceProvider.GetRequiredService<IAccountsReadQueries>();

        var extract = await transactions.GetAnalyticalExtractAsync(parsed.Filter, cancellationToken);
        if (extract.Error is not null && extract.Items.Count == 0 && !extract.ProjectionComplete)
        {
            return McpToolDispatcher.CreateErrorResult("query_error", extract.Error);
        }

        var accountsById = (await accounts.GetAccountsAsync(false, cancellationToken)).ToDictionary(a => a.ExternalId, a => a.Name);
        var cardsById = (await accounts.GetCreditCardsAsync(false, cancellationToken)).ToDictionary(c => c.ExternalId, c => c.Name);

        var pageItems = extract.Items.Skip(offset).Take(pageSize).Select(item =>
        {
            var e = item.Entry;
            return new
            {
                id = item.IsProjected ? (Guid?)null : e.ExternalId,
                description = e.MerchantName,
                kind = e.Kind == CategoryKind.Income ? "income" : "expense",
                amountCents = McpInputValidator.ToCents(e.Amount),
                date = e.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                referenceMonth = McpInputValidator.FormatMonth(e.Month),
                category = item.CategoryName,
                subcategory = item.SubcategoryName,
                isCategoryActive = item.IsCategoryActive,
                isSubcategoryActive = item.IsSubcategoryActive,
                paymentMedium = e.CardExternalId is not null ? "card" : "non_card",
                accountName = accountsById.GetValueOrDefault(e.AccountExternalId),
                cardName = e.CardExternalId is { } cid ? cardsById.GetValueOrDefault(cid) : null,
                isEffective = e.IsEffective,
                effectiveDate = e.EffectiveDate?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                isProjected = item.IsProjected,
                origin = item.Origin,
                isInvoiceAdjustment = e.IsInvoiceAdjustment,
                installmentNumber = e.InstallmentNumber,
                installmentCount = e.InstallmentCount,
                repetitionNumber = e.RepetitionNumber,
                repetitionCount = e.RepetitionCount,
                recurringSeriesId = e.RecurringEntryExternalId,
                recurringDay = item.RecurringDay,
                occurrenceMonth = e.OccurrenceMonth is { } om ? $"{om.Year:D4}-{om.Month:D2}" : null,
            };
        }).ToArray();

        var hasMore = offset + pageItems.Length < extract.Items.Count;
        var nextCursor = hasMore
            ? cursorCodec.Encode(context.Connection.ExternalId, context.Connection.Version, Name, parsed.FilterFingerprint, offset + pageItems.Length)
            : null;

        var projectionStatus = !extract.ProjectionComplete
            ? McpProjectionStatus.IncompleteProjection
            : extract.Items.Any(i => i.IsProjected)
                ? McpProjectionStatus.IncludesProjected
                : McpProjectionStatus.RegisteredOnly;

        var cutoff = DateOnly.FromDateTime(clock.GetLocalNow().DateTime).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var envelope = new McpResponseEnvelope<object>(
            McpJson.DefaultSchemaVersion,
            Name,
            McpJson.DefaultCurrency,
            McpJson.DefaultTimezone,
            cutoff,
            parsed.TemporalBasisName,
            projectionStatus,
            parsed.FiltersEcho,
            new McpPagination(pageSize, pageItems.Length, extract.Items.Count, hasMore, nextCursor),
            new
            {
                totals = new
                {
                    registeredIncomeCents = McpInputValidator.ToCents(extract.RegisteredIncome),
                    projectedIncomeCents = McpInputValidator.ToCents(extract.ProjectedIncome),
                    totalIncomeCents = McpInputValidator.ToCents(extract.TotalIncome),
                    registeredExpensesCents = McpInputValidator.ToCents(extract.RegisteredExpenses),
                    projectedExpensesCents = McpInputValidator.ToCents(extract.ProjectedExpenses),
                    totalExpensesCents = McpInputValidator.ToCents(extract.TotalExpenses),
                    invoiceAdjustmentsCents = McpInputValidator.ToCents(extract.InvoiceAdjustments),
                    netResultCents = McpInputValidator.ToCents(extract.NetResult),
                },
                items = pageItems,
            });

        return McpJson.BuildToolResult(envelope, options.MaxResponseBytes);
    }
}
