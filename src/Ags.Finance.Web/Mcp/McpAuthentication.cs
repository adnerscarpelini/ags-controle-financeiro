using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Ags.Finance.Modules.Identity.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Ags.Finance.Web.Mcp;

internal static class McpAuthentication
{
    public const string SchemeName = "McpBearer";
    public const string PolicyName = "McpBearerOnly";
    public const string ConnectionIdClaim = "ags:mcp-connection-id";
    public const string ConnectionVersionClaim = "ags:mcp-connection-version";
    public const string ConnectionNameClaim = "ags:mcp-connection-name";
    public const string PermissionClaim = "ags:mcp-permission";
    public const string ConnectionItemKey = "ags:mcp-connection";
}

internal sealed class McpBearerAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IMcpConnectionAuthenticator authenticator)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Path.StartsWithSegments(McpOptions.EndpointPath, StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var header = Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(header)
            || !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var token = header["Bearer ".Length..].Trim();
        if (token.Length == 0)
        {
            return AuthenticateResult.Fail("Credencial MCP ausente.");
        }

        var connection = await authenticator.AuthenticateAsync(token, Context.RequestAborted);
        if (connection is null)
        {
            return AuthenticateResult.Fail("Credencial MCP inválida, expirada, revogada ou serviço desativado.");
        }

        var claims = new List<Claim>
        {
            new(McpAuthentication.ConnectionIdClaim, connection.ExternalId.ToString()),
            new(McpAuthentication.ConnectionVersionClaim, connection.Version.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(McpAuthentication.ConnectionNameClaim, connection.Name),
        };

        foreach (var permission in connection.Permissions)
        {
            claims.Add(new Claim(McpAuthentication.PermissionClaim, permission));
        }

        var identity = new ClaimsIdentity(claims, McpAuthentication.SchemeName);
        var principal = new ClaimsPrincipal(identity);
        Context.Items[McpAuthentication.ConnectionItemKey] = connection;

        return AuthenticateResult.Success(new AuthenticationTicket(principal, McpAuthentication.SchemeName));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer realm=\"ags-mcp\"";
        Response.ContentType = "application/json; charset=utf-8";
        await Response.WriteAsync(
            JsonSerializer.Serialize(new { error = "unauthorized", message = "Autenticação Bearer MCP obrigatória." }),
            Context.RequestAborted);
    }

    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        Response.ContentType = "application/json; charset=utf-8";
        await Response.WriteAsync(
            JsonSerializer.Serialize(new { error = "forbidden", message = "Acesso MCP recusado." }),
            Context.RequestAborted);
    }
}
