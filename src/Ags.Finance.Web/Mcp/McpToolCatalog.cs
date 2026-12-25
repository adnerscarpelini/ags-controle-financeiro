using Ags.Finance.Modules.Identity.Contracts;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp;

/// <summary>Catálogo explícito de ferramentas MCP com negação por padrão e validação de permissões.</summary>
internal sealed class McpToolCatalog
{
    private readonly Dictionary<string, IMcpTool> _toolsByName;

    public McpToolCatalog(IEnumerable<IMcpTool> tools)
    {
        _toolsByName = new Dictionary<string, IMcpTool>(StringComparer.Ordinal);
        foreach (var tool in tools)
        {
            if (string.IsNullOrWhiteSpace(tool.Name))
            {
                throw new InvalidOperationException("Toda ferramenta MCP precisa declarar um nome explícito.");
            }

            if (string.IsNullOrWhiteSpace(tool.PermissionKey) || !McpPermissions.IsKnown(tool.PermissionKey))
            {
                throw new InvalidOperationException(
                    $"A ferramenta MCP '{tool.Name}' declara permissão ausente ou desconhecida ('{tool.PermissionKey}').");
            }

            if (!_toolsByName.TryAdd(tool.Name, tool))
            {
                throw new InvalidOperationException($"Ferramenta MCP duplicada no catálogo: '{tool.Name}'.");
            }
        }
    }

    public IReadOnlyCollection<IMcpTool> All => _toolsByName.Values;

    public IReadOnlySet<string> GetPublishedPermissions()
    {
        return _toolsByName.Values
            .Where(t => t.IsPublished)
            .Select(t => t.PermissionKey)
            .ToHashSet(StringComparer.Ordinal);
    }

    public IReadOnlyList<Tool> GetAuthorizedProtocolTools(McpAuthenticatedConnection connection)
    {
        return _toolsByName.Values
            .Where(t => t.IsPublished && connection.Permissions.Contains(t.PermissionKey))
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .Select(ToProtocolTool)
            .ToArray();
    }

    public IMcpTool? FindAuthorizedTool(string? toolName, McpAuthenticatedConnection connection)
    {
        if (string.IsNullOrWhiteSpace(toolName))
        {
            return null;
        }

        if (!_toolsByName.TryGetValue(toolName, out var tool) || !tool.IsPublished)
        {
            return null;
        }

        return connection.Permissions.Contains(tool.PermissionKey) ? tool : null;
    }

    private static Tool ToProtocolTool(IMcpTool tool)
    {
        return new Tool
        {
            Name = tool.Name,
            Title = tool.Title,
            Description = tool.Description,
            InputSchema = tool.InputSchema,
            OutputSchema = tool.OutputSchema,
            Annotations = new ToolAnnotations
            {
                Title = tool.Title,
                ReadOnlyHint = true,
                DestructiveHint = false,
                IdempotentHint = true,
                OpenWorldHint = false,
            },
        };
    }
}
