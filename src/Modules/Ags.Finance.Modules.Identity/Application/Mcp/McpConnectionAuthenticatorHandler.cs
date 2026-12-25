using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Identity.Domain;

namespace Ags.Finance.Modules.Identity.Application.Mcp;

internal sealed class McpConnectionAuthenticatorHandler(
    IMcpStore mcpStore,
    IUserStore userStore,
    TimeProvider clock) : IMcpConnectionAuthenticator
{
    public async Task<McpAuthenticatedConnection?> AuthenticateAsync(string token, CancellationToken cancellationToken = default)
    {
        if (!McpTokenCodec.TryExtractLookupPrefix(token, out var prefix))
        {
            return null;
        }

        var settings = await mcpStore.GetOrCreateSettingsAsync(cancellationToken);
        if (!settings.IsEnabled)
        {
            return null;
        }

        var user = await userStore.GetAsync(cancellationToken);
        if (user is null)
        {
            return null;
        }

        var connection = await mcpStore.FindByTokenPrefixAsync(prefix, cancellationToken);
        if (connection is null || !McpTokenCodec.Verify(token, connection.SecretHash))
        {
            return null;
        }

        if (!connection.IsValidForAuthentication(clock.GetUtcNow(), user.SecurityStamp, settings.InstallationGeneration))
        {
            return null;
        }

        return ToAuthenticated(connection);
    }

    public async Task<McpAuthenticatedConnection?> RevalidateAsync(Guid externalId, int expectedVersion, CancellationToken cancellationToken = default)
    {
        var settings = await mcpStore.GetOrCreateSettingsAsync(cancellationToken);
        if (!settings.IsEnabled)
        {
            return null;
        }

        var user = await userStore.GetAsync(cancellationToken);
        if (user is null)
        {
            return null;
        }

        var connection = await mcpStore.FindByExternalIdAsync(externalId, cancellationToken);
        if (connection is null || connection.Version != expectedVersion)
        {
            return null;
        }

        if (!connection.IsValidForAuthentication(clock.GetUtcNow(), user.SecurityStamp, settings.InstallationGeneration))
        {
            return null;
        }

        return ToAuthenticated(connection);
    }

    private static McpAuthenticatedConnection ToAuthenticated(McpConnection connection)
    {
        return new McpAuthenticatedConnection(
            connection.ExternalId,
            connection.Name,
            connection.Version,
            connection.ExpiresAt,
            new HashSet<string>(connection.GetPermissions(), StringComparer.Ordinal));
    }
}
