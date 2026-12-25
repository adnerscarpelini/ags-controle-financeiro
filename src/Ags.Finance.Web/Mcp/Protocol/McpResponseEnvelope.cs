using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp.Protocol;

internal static class McpProjectionStatus
{
    public const string RegisteredOnly = "registered_only";
    public const string IncludesProjected = "includes_projected";
    public const string IncompleteProjection = "incomplete_projection";
}

internal sealed record McpPagination(
    int PageSize,
    int ReturnedCount,
    int TotalCount,
    bool HasMore,
    string? NextCursor,
    string? NextPeriod = null);

internal sealed record McpResponseEnvelope<TData>(
    string SchemaVersion,
    string Tool,
    string Currency,
    string Timezone,
    string CutoffDate,
    string TemporalBasis,
    string ProjectionStatus,
    object Filters,
    McpPagination? Pagination,
    TData Data);

internal static class McpJson
{
    public const string DefaultSchemaVersion = "1.0";
    public const string DefaultCurrency = "BRL";
    public const string DefaultTimezone = "America/Sao_Paulo";

    public static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    public static CallToolResult BuildToolResult<TData>(
        McpResponseEnvelope<TData> envelope,
        int maxResponseBytes = McpOptions.DefaultMaxResponseBytes)
    {
        var json = JsonSerializer.Serialize(envelope, SerializerOptions);
        var byteCount = Encoding.UTF8.GetByteCount(json);
        if (byteCount > maxResponseBytes)
        {
            return McpToolDispatcher.CreateErrorResult(
                "response_too_large",
                "A resposta ultrapassou o limite de tamanho permitido para uma única chamada MCP.",
                "Reduza pageSize (máximo 200) ou divida o período em janelas menores.");
        }

        return new CallToolResult
        {
            IsError = false,
            Content = [new TextContentBlock { Text = json }],
        };
    }

    public static JsonElement ParseSchema(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}
