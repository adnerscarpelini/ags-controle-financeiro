using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp;

internal static class McpSetup
{
    public static IServiceCollection AddAgsMcp(this IServiceCollection services, IConfiguration configuration)
    {
        var options = McpOptions.FromConfiguration(configuration);
        services.AddSingleton(options);
        services.AddScoped<McpAdminSessionValidator>();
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
