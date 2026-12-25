using System.Text.Json;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.Web.Mcp.Protocol;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp.Tools;

/// <summary>Ferramenta MCP `resumo_periodo` (#190): totais agregados de receitas, despesas e resultado do intervalo completo.</summary>
internal sealed class ResumoPeriodoTool(
    IMcpReadOnlyScopeFactory readOnlyScopeFactory,
    McpOptions options,
    TimeProvider clock) : IMcpTool
{
    private static readonly HashSet<string> s_allowedKeys = new(StringComparer.Ordinal)
    {
        "temporalBasis", "fromDate", "toDate", "fromMonth", "toMonth",
        "kind", "categoryId", "subcategoryId", "categoryPath",
        "accountId", "cardId", "paymentMedium", "isEffective",
        "recurrence", "origin",
    };

    private static readonly JsonElement s_inputSchema = McpJson.ParseSchema("""
        {
          "type": "object",
          "additionalProperties": false,
          "properties": {
            "temporalBasis": { "type": "string", "enum": ["purchase_date", "invoice_reference"] },
            "fromDate": { "type": "string" },
            "toDate": { "type": "string" },
            "fromMonth": { "type": "string" },
            "toMonth": { "type": "string" },
            "kind": { "type": "string", "enum": ["income", "expense"] },
            "categoryId": { "type": "string", "format": "uuid" },
            "subcategoryId": { "type": "string", "format": "uuid" },
            "categoryPath": { "type": "string" },
            "accountId": { "type": "string", "format": "uuid" },
            "cardId": { "type": "string", "format": "uuid" },
            "paymentMedium": { "type": "string", "enum": ["all", "card", "non_card"] },
            "isEffective": { "type": "boolean" },
            "recurrence": { "type": "string", "enum": ["all", "fixed", "non_fixed"] },
            "origin": { "type": "string" }
          }
        }
        """);

    public string Name => McpPermissions.ResumoPeriodo;
    public string PermissionKey => McpPermissions.ResumoPeriodo;
    public string Title => "Resumo financeiro do período";
    public string Description => "Soma receitas, despesas líquidas positivas e resultado orçamentário do intervalo completo, por mês e no total, separando registrado, pendente e projetado sem expor itens individuais.";
    public JsonElement InputSchema => s_inputSchema;
    public JsonElement? OutputSchema => null;

    public async Task<CallToolResult> ExecuteAsync(McpToolExecutionContext context, CancellationToken cancellationToken)
    {
        var (parsed, err, hint) = AnalyticalFilterParser.Parse(context.Arguments, options, allowText: false, s_allowedKeys);
        if (parsed is null)
        {
            return McpToolDispatcher.CreateErrorResult("invalid_parameters", err!, hint);
        }

        await using var scope = readOnlyScopeFactory.CreateScope();
        var transactions = scope.ServiceProvider.GetRequiredService<ITransactionsReadQueries>();

        var extract = await transactions.GetAnalyticalExtractAsync(parsed.Filter, cancellationToken);
        if (extract.Error is not null && extract.Items.Count == 0 && !extract.ProjectionComplete)
        {
            return McpToolDispatcher.CreateErrorResult("query_error", extract.Error);
        }

        var byMonth = extract.Items
            .GroupBy(i => parsed.Filter.Basis == AnalyticalTemporalBasis.PurchaseDate
                ? $"{i.Entry.Date.Year:D4}-{i.Entry.Date.Month:D2}"
                : McpInputValidator.FormatMonth(i.Entry.Month))
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                long regInc = 0, projInc = 0, pendInc = 0, regExp = 0, projExp = 0, pendExp = 0;
                foreach (var item in g)
                {
                    if (item.Entry.IsInvoiceAdjustment)
                    {
                        regExp += McpInputValidator.ToCents(-item.Entry.Amount);
                        continue;
                    }

                    if (item.Entry.Kind == CategoryKind.Income)
                    {
                        var val = McpInputValidator.ToCents(item.Entry.Amount);
                        if (item.IsProjected) { projInc += val; }
                        else
                        {
                            regInc += val;
                            if (!item.Entry.IsEffective) { pendInc += val; }
                        }
                    }
                    else
                    {
                        var val = McpInputValidator.ToCents(-item.Entry.Amount);
                        if (item.IsProjected) { projExp += val; }
                        else
                        {
                            regExp += val;
                            if (!item.Entry.IsEffective) { pendExp += val; }
                        }
                    }
                }

                return new
                {
                    month = g.Key,
                    itemCount = g.Count(),
                    hasMovements = g.Any(),
                    registeredIncomeCents = regInc,
                    projectedIncomeCents = projInc,
                    pendingIncomeCents = pendInc,
                    totalIncomeCents = regInc + projInc,
                    registeredExpensesCents = regExp,
                    projectedExpensesCents = projExp,
                    pendingExpensesCents = pendExp,
                    totalExpensesCents = regExp + projExp,
                    netResultCents = (regInc + projInc) - (regExp + projExp),
                };
            })
            .ToArray();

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
            null,
            new
            {
                signConvention = "Despesas são expressas como inteiros positivos em centavos; ajustes de fatura a crédito reduzem despesas líquidas. Resultado = receitas - despesas. Saldo orçamentário não equivale ao saldo bancário.",
                hasMovements = extract.Items.Count > 0,
                totalItemCount = extract.Items.Count,
                projectionComplete = extract.ProjectionComplete,
                projectionWarning = extract.ProjectionComplete ? null : extract.Error,
                registeredIncomeCents = McpInputValidator.ToCents(extract.RegisteredIncome),
                projectedIncomeCents = McpInputValidator.ToCents(extract.ProjectedIncome),
                totalIncomeCents = McpInputValidator.ToCents(extract.TotalIncome),
                registeredExpensesCents = McpInputValidator.ToCents(extract.RegisteredExpenses),
                projectedExpensesCents = McpInputValidator.ToCents(extract.ProjectedExpenses),
                totalExpensesCents = McpInputValidator.ToCents(extract.TotalExpenses),
                invoiceAdjustmentsCents = McpInputValidator.ToCents(extract.InvoiceAdjustments),
                netResultCents = McpInputValidator.ToCents(extract.NetResult),
                byMonth,
            });

        return McpJson.BuildToolResult(envelope, options.MaxResponseBytes);
    }
}
