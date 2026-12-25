using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;

namespace Ags.Finance.Web.Mcp;

/// <summary>Valida HTTPS, Host e Origin nas chamadas ao endpoint MCP antes da autenticação.</summary>
internal static class McpOriginAndHostMiddleware
{
    public static IApplicationBuilder UseMcpSecurity(this IApplicationBuilder app)
    {
        return app.Use(async (context, next) =>
        {
            if (!context.Request.Path.StartsWithSegments(McpOptions.EndpointPath, StringComparison.OrdinalIgnoreCase))
            {
                await next(context);
                return;
            }

            if (context.Features.Get<IStatusCodePagesFeature>() is { } statusCodePages)
            {
                statusCodePages.Enabled = false;
            }

            var options = context.RequestServices.GetRequiredService<McpOptions>();

            if (!context.Request.IsHttps && !options.AllowHttpForTesting)
            {
                await WriteForbiddenAsync(context, "O endpoint MCP exige HTTPS.");
                return;
            }

            if (!IsHostAllowed(context.Request.Host, options))
            {
                await WriteForbiddenAsync(context, "Host não permitido para o endpoint MCP.");
                return;
            }

            if (context.Request.Headers.TryGetValue("Origin", out var originValues)
                && !string.IsNullOrWhiteSpace(originValues.ToString())
                && !IsOriginAllowed(originValues.ToString(), options))
            {
                await WriteForbiddenAsync(context, "Origem não permitida para o endpoint MCP.");
                return;
            }

            await next(context);
        });
    }

    private static bool IsHostAllowed(HostString host, McpOptions options)
    {
        if (!host.HasValue)
        {
            return false;
        }

        if (options.CanonicalBaseUri is null && options.AllowedHosts.Count == 0)
        {
            return true;
        }

        var requestHost = host.Value;
        if (options.CanonicalBaseUri is not null
            && (string.Equals(requestHost, options.CanonicalBaseUri.Authority, StringComparison.OrdinalIgnoreCase)
                || string.Equals(host.Host, options.CanonicalBaseUri.Host, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return options.AllowedHosts.Any(allowed =>
            string.Equals(requestHost, allowed, StringComparison.OrdinalIgnoreCase)
            || string.Equals(host.Host, allowed, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsOriginAllowed(string origin, McpOptions options)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var parsed))
        {
            return false;
        }

        var normalizedOrigin = $"{parsed.Scheme}://{parsed.Authority}";
        if (options.CanonicalBaseUri is not null)
        {
            var canonicalOrigin = $"{options.CanonicalBaseUri.Scheme}://{options.CanonicalBaseUri.Authority}";
            if (string.Equals(normalizedOrigin, canonicalOrigin, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return options.AllowedOrigins.Any(allowed =>
            string.Equals(normalizedOrigin, allowed.TrimEnd('/'), StringComparison.OrdinalIgnoreCase));
    }

    private static Task WriteForbiddenAsync(HttpContext context, string message)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json; charset=utf-8";
        return context.Response.WriteAsync(
            JsonSerializer.Serialize(new { error = "forbidden", message }),
            context.RequestAborted);
    }
}
