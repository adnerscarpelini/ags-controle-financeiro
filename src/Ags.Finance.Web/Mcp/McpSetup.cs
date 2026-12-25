using Ags.Finance.Web.Mcp.Protocol;
using Ags.Finance.Web.Mcp.Tools;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp;

internal static class McpSetup
{
    public static IServiceCollection AddAgsMcp(this IServiceCollection services, IConfiguration configuration)
    {
        var options = McpOptions.FromConfiguration(configuration);
        services.AddSingleton(options);
        services.AddScoped<McpAdminSessionValidator>();
        services.AddSingleton<IMcpReadOnlyScopeFactory, McpReadOnlyScopeFactory>();
        services.AddSingleton<McpMaintenanceCoordinator>();
        services.AddSingleton<McpCursorCodec>();
        services.AddSingleton<McpRateLimiter>();
        services.AddSingleton<IMcpTool, LancamentosTool>();
        services.AddSingleton<IMcpTool, ResumoPeriodoTool>();
        services.AddSingleton<IMcpTool, TotaisPorCategoriaTool>();
        services.AddSingleton<IMcpTool, SaldosTool>();
        services.AddSingleton<IMcpTool, ExtratoCaixaTool>();
        services.AddSingleton<IMcpTool, FaturasTool>();
        services.AddSingleton<IMcpTool, LimitesCartaoTool>();
        services.AddSingleton<IMcpTool, ProjetarCaixaTool>();
        services.AddSingleton<IMcpTool, GastosCompartilhadosTool>();
        services.AddSingleton<IMcpTool, CompararCashbackTool>();
        services.AddSingleton<McpToolCatalog>();
        services.AddSingleton<McpToolDispatcher>();
        services.AddHttpContextAccessor();

        services.AddMcpServer(serverOptions =>
            {
                serverOptions.ServerInfo = new Implementation
                {
                    Name = "ags-controle-financeiro",
                    Version = "1.0.0",
                };
            })
            .WithHttpTransport(transport =>
            {
                transport.Stateless = true;
            })
            .WithListToolsHandler((context, ct) =>
            {
                var dispatcher = context.Services!.GetRequiredService<McpToolDispatcher>();
                return dispatcher.ListToolsAsync(ct);
            })
            .WithCallToolHandler((context, ct) =>
            {
                var dispatcher = context.Services!.GetRequiredService<McpToolDispatcher>();
                return dispatcher.CallToolAsync(context.Params, ct);
            });

        return services;
    }

    public static IEndpointRouteBuilder MapAgsMcp(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMcp(McpOptions.EndpointPath)
            .RequireAuthorization(McpAuthentication.PolicyName);
        return endpoints;
    }
}
