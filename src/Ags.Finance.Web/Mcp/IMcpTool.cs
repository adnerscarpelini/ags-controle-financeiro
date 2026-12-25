using System.Text.Json;
using Ags.Finance.Modules.Identity.Contracts;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp;

internal sealed record McpToolExecutionContext(
    McpAuthenticatedConnection Connection,
    IReadOnlyDictionary<string, JsonElement>? Arguments,
    IServiceProvider RequestServices);

/// <summary>Contrato de uma ferramenta MCP somente leitura explicitamente autorizada.</summary>
internal interface IMcpTool
{
    string Name { get; }

    string PermissionKey { get; }

    string Title { get; }

    string Description { get; }

    JsonElement InputSchema { get; }

    JsonElement? OutputSchema { get; }

    bool IsPublished => true;

    Task<CallToolResult> ExecuteAsync(McpToolExecutionContext context, CancellationToken cancellationToken);
}
