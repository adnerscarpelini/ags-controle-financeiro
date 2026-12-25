using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Web.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;

namespace Ags.Finance.Web.Mcp;

/// <summary>Revalida a sessão do proprietário no servidor antes de qualquer ação administrativa de MCP.</summary>
internal sealed class McpAdminSessionValidator(
    AuthenticationStateProvider authStateProvider,
    IValidateSession validateSession)
{
    public async Task<bool> IsOwnerSessionValidAsync(CancellationToken cancellationToken = default)
    {
        var state = await authStateProvider.GetAuthenticationStateAsync();
        var user = state.User;
        if (user.Identity?.IsAuthenticated != true
            || !string.Equals(user.Identity.AuthenticationType, CookieAuthenticationDefaults.AuthenticationScheme, StringComparison.Ordinal))
        {
            return false;
        }

        if (!SessionClaims.TryRead(user, out var userId, out var securityStamp))
        {
            return false;
        }

        return await validateSession.ExecuteAsync(userId, securityStamp, cancellationToken);
    }
}
