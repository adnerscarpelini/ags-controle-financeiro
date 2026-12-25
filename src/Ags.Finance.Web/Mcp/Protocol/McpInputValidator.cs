using System.Globalization;
using System.Text.Json;
using Ags.Finance.SharedKernel;

namespace Ags.Finance.Web.Mcp.Protocol;

/// <summary>Validação estrita de parâmetros de entrada MCP, sem campos desconhecidos ou intervalos inválidos.</summary>
internal static class McpInputValidator
{
    public static string? RejectUnknownParameters(
        IReadOnlyDictionary<string, JsonElement>? arguments,
        IReadOnlySet<string> allowedParameters)
    {
        if (arguments is null)
        {
            return null;
        }

        foreach (var key in arguments.Keys)
        {
            if (!allowedParameters.Contains(key))
            {
                return $"Parâmetro não permitido: '{key}'.";
            }
        }

        return null;
    }

    public static (string? Value, string? Error) ReadOptionalString(
        IReadOnlyDictionary<string, JsonElement>? arguments,
        string name)
    {
        if (arguments is null || !arguments.TryGetValue(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return (null, null);
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            return (null, $"O parâmetro '{name}' deve ser texto.");
        }

        var value = element.GetString()?.Trim();
        return (string.IsNullOrEmpty(value) ? null : value, null);
    }

    public static (bool? Value, string? Error) ReadOptionalBool(
        IReadOnlyDictionary<string, JsonElement>? arguments,
        string name)
    {
        if (arguments is null || !arguments.TryGetValue(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return (null, null);
        }

        if (element.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return (null, $"O parâmetro '{name}' deve ser booleano.");
        }

        return (element.GetBoolean(), null);
    }

    public static (Guid? Value, string? Error) ReadOptionalGuid(
        IReadOnlyDictionary<string, JsonElement>? arguments,
        string name)
    {
        var (raw, error) = ReadOptionalString(arguments, name);
        if (error is not null || raw is null)
        {
            return (null, error);
        }

        return Guid.TryParse(raw, out var parsed)
            ? (parsed, null)
            : (null, $"O parâmetro '{name}' deve ser um UUID válido.");
    }

    public static (long? Value, string? Error) ReadOptionalCents(
        IReadOnlyDictionary<string, JsonElement>? arguments,
        string name,
        bool allowNegative = false)
    {
        if (arguments is null || !arguments.TryGetValue(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return (null, null);
        }

        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt64(out var value))
        {
            return (null, $"O parâmetro '{name}' deve ser um inteiro em centavos.");
        }

        if (!allowNegative && value < 0)
        {
            return (null, $"O parâmetro '{name}' não pode ser negativo.");
        }

        return (value, null);
    }

    public static (int PageSize, string? Error) ReadPageSize(
        IReadOnlyDictionary<string, JsonElement>? arguments,
        int defaultSize = McpOptions.DefaultPageSize,
        int maxSize = McpOptions.MaxPageSize)
    {
        if (arguments is null || !arguments.TryGetValue("pageSize", out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return (defaultSize, null);
        }

        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out var size))
        {
            return (0, "O parâmetro 'pageSize' deve ser um número inteiro.");
        }

        if (size < 1 || size > maxSize)
        {
            return (0, $"O parâmetro 'pageSize' deve estar entre 1 e {maxSize}.");
        }

        return (size, null);
    }

    public static (DateOnly? Value, string? Error) ReadOptionalDate(
        IReadOnlyDictionary<string, JsonElement>? arguments,
        string name)
    {
        var (raw, error) = ReadOptionalString(arguments, name);
        if (error is not null || raw is null)
        {
            return (null, error);
        }

        if (!DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return (null, $"O parâmetro '{name}' deve usar o formato ISO YYYY-MM-DD.");
        }

        return (date, null);
    }

    public static (ReferenceMonth? Value, string? Error) ReadOptionalMonth(
        IReadOnlyDictionary<string, JsonElement>? arguments,
        string name)
    {
        var (raw, error) = ReadOptionalString(arguments, name);
        if (error is not null || raw is null)
        {
            return (null, error);
        }

        if (raw.Length != 7 || raw[4] != '-'
            || !int.TryParse(raw[..4], NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            || !int.TryParse(raw[5..7], NumberStyles.None, CultureInfo.InvariantCulture, out var month)
            || month < 1 || month > 12)
        {
            return (null, $"O parâmetro '{name}' deve usar o formato YYYY-MM.");
        }

        return (new ReferenceMonth(year, month), null);
    }

    public static (string? Error, string? Hint) ValidateDateRange(DateOnly from, DateOnly to, int maxMonths)
    {
        if (from > to)
        {
            return ("O período informado está invertido: a data inicial é posterior à data final.", null);
        }

        var months = ((to.Year - from.Year) * 12) + (to.Month - from.Month) + 1;
        if (months > maxMonths)
        {
            return (
                $"O intervalo excede o limite de {maxMonths} meses por chamada.",
                $"Divida a consulta em janelas sucessivas de até {maxMonths} meses (por exemplo, até {from.AddMonths(maxMonths).AddDays(-1):yyyy-MM-dd}).");
        }

        return (null, null);
    }

    public static (string? Error, string? Hint) ValidateMonthRange(ReferenceMonth from, ReferenceMonth to, int maxMonths)
    {
        if (from.CompareTo(to) > 0)
        {
            return ("O período de meses está invertido: o mês inicial é posterior ao mês final.", null);
        }

        var months = ((to.Year - from.Year) * 12) + (to.Month - from.Month) + 1;
        if (months > maxMonths)
        {
            return (
                $"O intervalo excede o limite de {maxMonths} meses por chamada.",
                $"Divida a consulta em janelas sucessivas de até {maxMonths} meses.");
        }

        return (null, null);
    }

    public static long ToCents(Money money)
    {
        return (long)decimal.Round(money.Amount * 100m, 0, MidpointRounding.AwayFromZero);
    }

    public static string FormatMonth(ReferenceMonth month)
    {
        return $"{month.Year:D4}-{month.Month:D2}";
    }
}
