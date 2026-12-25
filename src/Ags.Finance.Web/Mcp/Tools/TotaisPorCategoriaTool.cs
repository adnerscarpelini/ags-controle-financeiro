using System.Text.Json;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.Web.Mcp.Protocol;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp.Tools;

/// <summary>Ferramenta MCP `totais_por_categoria` (#191): agrupamento por categoria/subcategoria e comparação mês-a-data.</summary>
internal sealed class TotaisPorCategoriaTool(
    IMcpReadOnlyScopeFactory readOnlyScopeFactory,
    McpOptions options,
    TimeProvider clock) : IMcpTool
{
    private static readonly HashSet<string> s_allowedKeys = new(StringComparer.Ordinal)
    {
        "temporalBasis", "fromDate", "toDate", "fromMonth", "toMonth",
        "kind", "categoryId", "subcategoryId", "categoryPath",
        "accountId", "cardId", "paymentMedium", "isEffective",
        "recurrence", "origin", "breakdownByMonth", "breakdownByMedium",
        "comparePreviousMonths",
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
            "origin": { "type": "string" },
            "breakdownByMonth": { "type": "boolean" },
            "breakdownByMedium": { "type": "boolean" },
            "comparePreviousMonths": { "type": "integer", "minimum": 1, "maximum": 12, "description": "Compara o acumulado do período atual contra o mesmo trecho dos N meses anteriores (apenas purchase_date)" }
          }
        }
        """);

    public string Name => McpPermissions.TotaisPorCategoria;
    public string PermissionKey => McpPermissions.TotaisPorCategoria;
    public string Title => "Totais por categoria e subcategoria";
    public string Description => "Agrupa receitas e despesas por categoria e subcategoria na mesma base do extrato, opcionalmente separando por mês, meio de pagamento ou comparando aumentos frente a meses anteriores.";
    public JsonElement InputSchema => s_inputSchema;
    public JsonElement? OutputSchema => null;

    public async Task<CallToolResult> ExecuteAsync(McpToolExecutionContext context, CancellationToken cancellationToken)
    {
        var (parsed, err, hint) = AnalyticalFilterParser.Parse(context.Arguments, options, allowText: false, s_allowedKeys);
        if (parsed is null)
        {
            return McpToolDispatcher.CreateErrorResult("invalid_parameters", err!, hint);
        }

        var (breakdownByMonth, e1) = McpInputValidator.ReadOptionalBool(context.Arguments, "breakdownByMonth");
        if (e1 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e1); }
        var (breakdownByMedium, e2) = McpInputValidator.ReadOptionalBool(context.Arguments, "breakdownByMedium");
        if (e2 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e2); }

        int? comparePrevious = null;
        if (context.Arguments?.TryGetValue("comparePreviousMonths", out var compEl) == true && compEl.ValueKind != JsonValueKind.Null)
        {
            if (compEl.ValueKind != JsonValueKind.Number || !compEl.TryGetInt32(out var n) || n < 1 || n > 12)
            {
                return McpToolDispatcher.CreateErrorResult("invalid_parameters", "O parâmetro 'comparePreviousMonths' deve ser um inteiro entre 1 e 12.");
            }

            if (parsed.Filter.Basis != AnalyticalTemporalBasis.PurchaseDate || parsed.Filter.FromDate is null || parsed.Filter.ToDate is null)
            {
                return McpToolDispatcher.CreateErrorResult("invalid_parameters", "A comparação com meses anteriores exige base 'purchase_date' com fromDate e toDate.");
            }

            comparePrevious = n;
        }

        await using var scope = readOnlyScopeFactory.CreateScope();
        var transactions = scope.ServiceProvider.GetRequiredService<ITransactionsReadQueries>();

        var extract = await transactions.GetAnalyticalExtractAsync(parsed.Filter, cancellationToken);
        if (extract.Error is not null && extract.Items.Count == 0 && !extract.ProjectionComplete)
        {
            return McpToolDispatcher.CreateErrorResult("query_error", extract.Error);
        }

        var totalExpensesCents = McpInputValidator.ToCents(extract.TotalExpenses);
        var totalIncomeCents = McpInputValidator.ToCents(extract.TotalIncome);

        var groups = extract.Items
            .GroupBy(i => (
                Kind: i.Entry.Kind,
                CategoryId: i.Entry.CategoryExternalId,
                i.CategoryName,
                SubcategoryId: i.Entry.SubcategoryExternalId,
                i.SubcategoryName,
                i.Entry.IsInvoiceAdjustment,
                Month: breakdownByMonth == true
                    ? (parsed.Filter.Basis == AnalyticalTemporalBasis.PurchaseDate
                        ? $"{i.Entry.Date.Year:D4}-{i.Entry.Date.Month:D2}"
                        : McpInputValidator.FormatMonth(i.Entry.Month))
                    : null,
                Medium: breakdownByMedium == true
                    ? (i.Entry.CardExternalId is not null ? "card" : "non_card")
                    : null))
            .Select(g =>
            {
                long reg = 0, proj = 0;
                foreach (var item in g)
                {
                    var cents = item.Entry.Kind == CategoryKind.Income
                        ? McpInputValidator.ToCents(item.Entry.Amount)
                        : McpInputValidator.ToCents(-item.Entry.Amount);
                    if (item.IsProjected) { proj += cents; } else { reg += cents; }
                }

                var net = reg + proj;
                var denom = g.Key.Kind == CategoryKind.Income ? totalIncomeCents : totalExpensesCents;
                var share = denom > 0 ? Math.Round(net * 100m / denom, 2, MidpointRounding.AwayFromZero) : 0m;

                return new
                {
                    kind = g.Key.Kind == CategoryKind.Income ? "income" : "expense",
                    categoryId = g.Key.CategoryId == Guid.Empty ? (Guid?)null : g.Key.CategoryId,
                    category = g.Key.CategoryName,
                    subcategoryId = g.Key.SubcategoryId == Guid.Empty ? (Guid?)null : g.Key.SubcategoryId,
                    subcategory = g.Key.SubcategoryName,
                    isInvoiceAdjustment = g.Key.IsInvoiceAdjustment,
                    month = g.Key.Month,
                    paymentMedium = g.Key.Medium,
                    registeredCents = reg,
                    projectedCents = proj,
                    netTotalCents = net,
                    sharePercent = share,
                    itemCount = g.Count(),
                };
            })
            .OrderByDescending(g => g.netTotalCents)
            .ToArray();

        object? comparison = null;
        if (comparePrevious is { } prevCount)
        {
            var currentFrom = parsed.Filter.FromDate!.Value;
            var currentTo = parsed.Filter.ToDate!.Value;

            var currentByCat = extract.Items
                .Where(i => i.Entry.Kind == CategoryKind.Expense)
                .GroupBy(i => i.CategoryName)
                .ToDictionary(g => g.Key, g => g.Sum(x => McpInputValidator.ToCents(-x.Entry.Amount)));

            var historyByCat = new Dictionary<string, List<long>>(StringComparer.Ordinal);
            var windows = new List<object>();

            for (var m = 1; m <= prevCount; m++)
            {
                var pFrom = ShiftDateClamped(currentFrom, -m);
                var pTo = ShiftDateClamped(currentTo, -m);
                var prevFilter = parsed.Filter with { FromDate = pFrom, ToDate = pTo };
                var prevExtract = await transactions.GetAnalyticalExtractAsync(prevFilter, cancellationToken);

                windows.Add(new
                {
                    fromDate = pFrom.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                    toDate = pTo.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                    hasMovements = prevExtract.Items.Count > 0,
                    projectionComplete = prevExtract.ProjectionComplete,
                });

                var catSums = prevExtract.Items
                    .Where(i => i.Entry.Kind == CategoryKind.Expense)
                    .GroupBy(i => i.CategoryName)
                    .ToDictionary(g => g.Key, g => g.Sum(x => McpInputValidator.ToCents(-x.Entry.Amount)));

                foreach (var cat in currentByCat.Keys.Union(catSums.Keys))
                {
                    if (!historyByCat.TryGetValue(cat, out var list))
                    {
                        // A categoria pode surgir apenas em uma janela mais antiga.
                        list = Enumerable.Repeat(0L, m - 1).ToList();
                        historyByCat[cat] = list;
                    }

                    list.Add(catSums.GetValueOrDefault(cat, 0));
                }
            }

            var deltas = currentByCat.Keys.Union(historyByCat.Keys)
                .Select(cat =>
                {
                    var currentVal = currentByCat.GetValueOrDefault(cat, 0);
                    var series = historyByCat.GetValueOrDefault(cat) ?? Enumerable.Repeat(0L, prevCount).ToList();
                    var avgCents = (long)Math.Round(series.Average(), MidpointRounding.AwayFromZero);
                    var diffCents = currentVal - avgCents;
                    decimal? diffPercent = avgCents > 0
                        ? Math.Round(diffCents * 100m / avgCents, 2, MidpointRounding.AwayFromZero)
                        : null;

                    return new
                    {
                        category = cat,
                        currentCents = currentVal,
                        previousAverageCents = avgCents,
                        previousValuesCents = series,
                        differenceCents = diffCents,
                        differencePercent = diffPercent,
                        isNewExpense = avgCents == 0 && currentVal > 0,
                    };
                })
                .OrderByDescending(d => d.differenceCents)
                .ToArray();

            comparison = new
            {
                comparedMonths = prevCount,
                windows,
                orderedByIncrease = deltas,
            };
        }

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
                totalIncomeCents,
                totalExpensesCents,
                groups,
                comparison,
            });

        return McpJson.BuildToolResult(envelope, options.MaxResponseBytes);
    }

    private static DateOnly ShiftDateClamped(DateOnly date, int monthsDelta)
    {
        var target = new DateOnly(date.Year, date.Month, 1).AddMonths(monthsDelta);
        var day = Math.Min(date.Day, DateTime.DaysInMonth(target.Year, target.Month));
        return new DateOnly(target.Year, target.Month, day);
    }
}
