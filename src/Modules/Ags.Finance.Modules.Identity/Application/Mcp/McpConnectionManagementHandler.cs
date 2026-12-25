using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Identity.Domain;

namespace Ags.Finance.Modules.Identity.Application.Mcp;

internal sealed class McpConnectionManagementHandler(
    IMcpStore mcpStore,
    IUserStore userStore,
    TimeProvider clock) : IMcpConnectionManagement
{
    public async Task<IReadOnlyList<McpConnectionSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        var settings = await mcpStore.GetOrCreateSettingsAsync(cancellationToken);
        var user = await userStore.GetAsync(cancellationToken);
        var connections = await mcpStore.ListConnectionsAsync(cancellationToken);
        var now = clock.GetUtcNow();

        return connections
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .Select(c => ToSummary(c, now, user?.SecurityStamp, settings.InstallationGeneration))
            .ToArray();
    }

    public async Task<CreateMcpConnectionResult> CreateAsync(CreateMcpConnectionRequest request, CancellationToken cancellationToken = default)
    {
        var settings = await mcpStore.GetOrCreateSettingsAsync(cancellationToken);
        if (!settings.IsEnabled)
        {
            return CreateMcpConnectionResult.Failure("Ative as Conexões MCP antes de emitir uma credencial.");
        }

        var user = await userStore.GetAsync(cancellationToken);
        if (user is null)
        {
            return CreateMcpConnectionResult.Failure("Nenhum usuário cadastrado para vincular a conexão MCP.");
        }

        var (plainToken, lookupPrefix, secretHash) = McpTokenCodec.Generate();
        var now = clock.GetUtcNow();
        var (connection, error) = McpConnection.Create(
            request.Name,
            lookupPrefix,
            secretHash,
            request.ExpiresAt,
            user.SecurityStamp,
            settings.InstallationGeneration,
            request.Permissions,
            now);

        if (connection is null)
        {
            return CreateMcpConnectionResult.Failure(error ?? "Não foi possível criar a conexão MCP.");
        }

        await mcpStore.AddConnectionAsync(connection, cancellationToken);
        await mcpStore.SaveChangesAsync(cancellationToken);

        return new CreateMcpConnectionResult(
            ToSummary(connection, now, user.SecurityStamp, settings.InstallationGeneration),
            plainToken,
            null);
    }

    public async Task<UpdateMcpConnectionResult> UpdateAsync(UpdateMcpConnectionRequest request, CancellationToken cancellationToken = default)
    {
        var settings = await mcpStore.GetOrCreateSettingsAsync(cancellationToken);
        var user = await userStore.GetAsync(cancellationToken);
        if (user is null)
        {
            return UpdateMcpConnectionResult.Failure("Nenhum usuário cadastrado.");
        }

        var connection = await mcpStore.FindByExternalIdAsync(request.ExternalId, cancellationToken);
        if (connection is null)
        {
            return UpdateMcpConnectionResult.Failure("Conexão MCP não encontrada.");
        }

        if (connection.Version != request.ExpectedVersion)
        {
            return UpdateMcpConnectionResult.VersionConflict(
                "Esta conexão foi alterada em outra aba ou sessão. Recarregue a lista antes de salvar.");
        }

        var now = clock.GetUtcNow();
        var error = connection.Update(
            request.ExpiresAt,
            request.Permissions,
            now,
            user.SecurityStamp,
            settings.InstallationGeneration);

        if (error is not null)
        {
            return UpdateMcpConnectionResult.Failure(error);
        }

        await mcpStore.SaveChangesAsync(cancellationToken);
        return new UpdateMcpConnectionResult(
            ToSummary(connection, now, user.SecurityStamp, settings.InstallationGeneration),
            false,
            null);
    }

    public async Task<bool> RevokeAsync(Guid externalId, CancellationToken cancellationToken = default)
    {
        var connection = await mcpStore.FindByExternalIdAsync(externalId, cancellationToken);
        if (connection is null)
        {
            return false;
        }

        if (connection.RevokedAt is null)
        {
            connection.Revoke(clock.GetUtcNow());
            await mcpStore.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    private static McpConnectionSummary ToSummary(
        McpConnection connection,
        DateTimeOffset now,
        string? currentUserSecurityStamp,
        Guid currentInstallationGeneration)
    {
        return new McpConnectionSummary(
            connection.ExternalId,
            connection.ShortId,
            connection.Name,
            connection.CreatedAt,
            connection.ExpiresAt,
            connection.LastUsedAt,
            connection.RevokedAt,
            connection.GetState(now, currentUserSecurityStamp, currentInstallationGeneration) switch
            {
                McpConnectionState.Active => McpConnectionStatus.Active,
                McpConnectionState.Expired => McpConnectionStatus.Expired,
                _ => McpConnectionStatus.Revoked,
            },
            connection.Version,
            connection.GetPermissions());
    }
}
