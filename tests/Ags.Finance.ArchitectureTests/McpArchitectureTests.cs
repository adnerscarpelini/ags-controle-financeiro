using System.Reflection;
using ArchUnitNET.Fluent;
using ArchUnitNET.xUnit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace Ags.Finance.ArchitectureTests;

public sealed class McpArchitectureTests
{
    private static readonly string[] s_forbiddenWritePrefixes =
    [
        "ICreate",
        "IUpdate",
        "IDelete",
        "IRemove",
        "IRecord",
        "IPay",
        "IClose",
        "IReopen",
        "IReceive",
        "IUndo",
        "IReset",
        "IChange",
        "IImport",
    ];

    private static readonly string[] s_forbiddenWriteSuffixes =
    [
        "Catalog",
        "Commands",
        "Writer",
        "Mutator",
    ];

    [Fact]
    public void McpAdapterDoesNotUseModuleInfrastructure()
    {
        IArchRule rule = Types().That().ResideInNamespaceMatching(@"^Ags\.Finance\.Web\.Mcp(\..+)?$")
            .Should().NotDependOnAnyTypesThat().ResideInNamespaceMatching(@"^Ags\.Finance\.Modules\.\w+\.Infrastructure(\..+)?$")
            .Because("o adaptador MCP só pode consumir contratos de leitura dos módulos, nunca a Infrastructure")
            .WithoutRequiringPositiveResults();

        rule.Check(ArchitectureModel.Architecture);
    }

    [Fact]
    public void ModuleDomainsDoNotReferenceMcpProtocol()
    {
        IArchRule rule = Types().That().ResideInNamespaceMatching(@"^Ags\.Finance\.Modules\.\w+\.Domain(\..+)?$")
            .Should().NotDependOnAnyTypesThat().ResideInNamespaceMatching(@"^ModelContextProtocol(\..+)?$")
            .Because("o domínio dos módulos não pode depender do protocolo MCP")
            .WithoutRequiringPositiveResults();

        rule.Check(ArchitectureModel.Architecture);
    }

    [Fact]
    public void McpToolHandlersDoNotInjectCommandContractsOrForbiddenModules()
    {
        var webAssembly = ArchitectureModel.WebAssembly;
        var toolTypes = webAssembly.GetTypes()
            .Where(type => type.Namespace is not null
                && type.Namespace.StartsWith("Ags.Finance.Web.Mcp.Tools", StringComparison.Ordinal)
                && !type.IsAbstract
                && !type.IsInterface)
            .ToList();

        var violations = new List<string>();
        foreach (var toolType in toolTypes)
        {
            foreach (var constructor in toolType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                foreach (var parameter in constructor.GetParameters())
                {
                    var paramType = parameter.ParameterType;
                    var fullName = paramType.FullName ?? paramType.Name;

                    if (fullName.StartsWith("Ags.Finance.Modules.Attachments.", StringComparison.Ordinal)
                        || fullName.StartsWith("Ags.Finance.Modules.Notifications.", StringComparison.Ordinal)
                        || fullName.StartsWith("Ags.Finance.Modules.Diagnostics.", StringComparison.Ordinal)
                        || fullName.StartsWith("Ags.Finance.Modules.Imports.", StringComparison.Ordinal))
                    {
                        violations.Add($"{toolType.Name} injeta módulo proibido no MCP: {fullName}");
                    }

                    if (fullName.StartsWith("Ags.Finance.Modules.", StringComparison.Ordinal)
                        && (s_forbiddenWritePrefixes.Any(prefix => paramType.Name.StartsWith(prefix, StringComparison.Ordinal))
                            || s_forbiddenWriteSuffixes.Any(suffix => paramType.Name.EndsWith(suffix, StringComparison.Ordinal))))
                    {
                        violations.Add($"{toolType.Name} injeta contrato com comandos/escrita: {fullName}");
                    }
                }
            }
        }

        Assert.True(violations.Count == 0, "Violações de fronteira MCP:\n" + string.Join('\n', violations));
    }
}
