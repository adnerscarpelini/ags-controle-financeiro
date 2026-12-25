using System.Text.Json;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;
using Ags.Finance.Web.Mcp.Protocol;

namespace Ags.Finance.Web.Mcp.Tools;

internal sealed record ParsedAnalyticalArgs(
    AnalyticalExtractFilter Filter,
    string TemporalBasisName,
    object FiltersEcho,
    string FilterFingerprint);

internal static class AnalyticalFilterParser
{
    public static (ParsedAnalyticalArgs? Parsed, string? Error, string? Hint) Parse(
        IReadOnlyDictionary<string, JsonElement>? arguments,
        McpOptions options,
        bool allowText,
        HashSet<string> allowedKeys)
    {
        var unknown = McpInputValidator.RejectUnknownParameters(arguments, allowedKeys);
        if (unknown is not null)
        {
            return (null, unknown, null);
        }

        var (basisRaw, err) = McpInputValidator.ReadOptionalString(arguments, "temporalBasis");
        if (err is not null) { return (null, err, null); }

        var (fromDate, e1) = McpInputValidator.ReadOptionalDate(arguments, "fromDate");
        if (e1 is not null) { return (null, e1, null); }
        var (toDate, e2) = McpInputValidator.ReadOptionalDate(arguments, "toDate");
        if (e2 is not null) { return (null, e2, null); }
        var (fromMonth, e3) = McpInputValidator.ReadOptionalMonth(arguments, "fromMonth");
        if (e3 is not null) { return (null, e3, null); }
        var (toMonth, e4) = McpInputValidator.ReadOptionalMonth(arguments, "toMonth");
        if (e4 is not null) { return (null, e4, null); }

        AnalyticalTemporalBasis basis;
        string basisName;
        if (string.Equals(basisRaw, "invoice_reference", StringComparison.OrdinalIgnoreCase))
        {
            basis = AnalyticalTemporalBasis.InvoiceReference;
            basisName = "invoice_reference";
        }
        else if (string.Equals(basisRaw, "purchase_date", StringComparison.OrdinalIgnoreCase))
        {
            basis = AnalyticalTemporalBasis.PurchaseDate;
            basisName = "purchase_date";
        }
        else if (basisRaw is null && fromMonth is not null && toMonth is not null && fromDate is null && toDate is null)
        {
            basis = AnalyticalTemporalBasis.InvoiceReference;
            basisName = "invoice_reference";
        }
        else if (basisRaw is null && fromDate is not null && toDate is not null && fromMonth is null && toMonth is null)
        {
            basis = AnalyticalTemporalBasis.PurchaseDate;
            basisName = "purchase_date";
        }
        else
        {
            return (null, "Informe 'temporalBasis' ('purchase_date' ou 'invoice_reference') e um único par de limites compatível (fromDate/toDate ou fromMonth/toMonth).", null);
        }

        if (basis == AnalyticalTemporalBasis.PurchaseDate)
        {
            if (fromDate is null || toDate is null || fromMonth is not null || toMonth is not null)
            {
                return (null, "Na base 'purchase_date', informe apenas 'fromDate' e 'toDate' (YYYY-MM-DD).", null);
            }

            var (rangeErr, hint) = McpInputValidator.ValidateDateRange(fromDate.Value, toDate.Value, options.MaxMonthsPerRange);
            if (rangeErr is not null) { return (null, rangeErr, hint); }
        }
        else
        {
            if (fromMonth is null || toMonth is null || fromDate is not null || toDate is not null)
            {
                return (null, "Na base 'invoice_reference', informe apenas 'fromMonth' e 'toMonth' (YYYY-MM).", null);
            }

            var (rangeErr, hint) = McpInputValidator.ValidateMonthRange(fromMonth.Value, toMonth.Value, options.MaxMonthsPerRange);
            if (rangeErr is not null) { return (null, rangeErr, hint); }
        }

        var (kindRaw, e5) = McpInputValidator.ReadOptionalString(arguments, "kind");
        if (e5 is not null) { return (null, e5, null); }
        CategoryKind? kind = kindRaw?.ToLowerInvariant() switch
        {
            null => null,
            "income" => CategoryKind.Income,
            "expense" => CategoryKind.Expense,
            _ => null,
        };
        if (kindRaw is not null && kind is null)
        {
            return (null, "O parâmetro 'kind' deve ser 'income' ou 'expense'.", null);
        }

        var (categoryId, e6) = McpInputValidator.ReadOptionalGuid(arguments, "categoryId");
        if (e6 is not null) { return (null, e6, null); }
        var (subcategoryId, e7) = McpInputValidator.ReadOptionalGuid(arguments, "subcategoryId");
        if (e7 is not null) { return (null, e7, null); }
        var (categoryPath, e8) = McpInputValidator.ReadOptionalString(arguments, "categoryPath");
        if (e8 is not null) { return (null, e8, null); }
        var (accountId, e9) = McpInputValidator.ReadOptionalGuid(arguments, "accountId");
        if (e9 is not null) { return (null, e9, null); }
        var (cardId, e10) = McpInputValidator.ReadOptionalGuid(arguments, "cardId");
        if (e10 is not null) { return (null, e10, null); }

        var (mediumRaw, e11) = McpInputValidator.ReadOptionalString(arguments, "paymentMedium");
        if (e11 is not null) { return (null, e11, null); }
        var medium = mediumRaw?.ToLowerInvariant() switch
        {
            null or "all" => PaymentMediumFilter.All,
            "card" => PaymentMediumFilter.CardOnly,
            "non_card" => PaymentMediumFilter.NonCardOnly,
            _ => (PaymentMediumFilter)(-1),
        };
        if ((int)medium < 0)
        {
            return (null, "O parâmetro 'paymentMedium' deve ser 'all', 'card' ou 'non_card'.", null);
        }

        var (isEffective, e12) = McpInputValidator.ReadOptionalBool(arguments, "isEffective");
        if (e12 is not null) { return (null, e12, null); }

        var (recRaw, e13) = McpInputValidator.ReadOptionalString(arguments, "recurrence");
        if (e13 is not null) { return (null, e13, null); }
        var recurrence = recRaw?.ToLowerInvariant() switch
        {
            null or "all" => RecurrenceFilterMode.All,
            "fixed" => RecurrenceFilterMode.FixedOnly,
            "non_fixed" => RecurrenceFilterMode.NonFixedOnly,
            _ => (RecurrenceFilterMode)(-1),
        };
        if ((int)recurrence < 0)
        {
            return (null, "O parâmetro 'recurrence' deve ser 'all', 'fixed' ou 'non_fixed'.", null);
        }

        var (origin, e14) = McpInputValidator.ReadOptionalString(arguments, "origin");
        if (e14 is not null) { return (null, e14, null); }

        string? text = null;
        if (allowText)
        {
            var (t, e15) = McpInputValidator.ReadOptionalString(arguments, "text");
            if (e15 is not null) { return (null, e15, null); }
            text = t;
        }

        var filter = new AnalyticalExtractFilter(
            basis,
            fromDate,
            toDate,
            fromMonth,
            toMonth,
            kind,
            categoryId,
            subcategoryId,
            categoryPath,
            accountId,
            cardId,
            medium,
            isEffective,
            recurrence,
            origin,
            text);

        var echo = new
        {
            temporalBasis = basisName,
            fromDate = fromDate?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            toDate = toDate?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            fromMonth = fromMonth is { } fm ? McpInputValidator.FormatMonth(fm) : null,
            toMonth = toMonth is { } tm ? McpInputValidator.FormatMonth(tm) : null,
            kind = kindRaw?.ToLowerInvariant(),
            categoryId,
            subcategoryId,
            categoryPath,
            accountId,
            cardId,
            paymentMedium = mediumRaw?.ToLowerInvariant() ?? "all",
            isEffective,
            recurrence = recRaw?.ToLowerInvariant() ?? "all",
            origin,
            text,
        };

        var fingerprint = JsonSerializer.Serialize(echo, McpJson.SerializerOptions);
        return (new ParsedAnalyticalArgs(filter, basisName, echo, fingerprint), null, null);
    }
}
