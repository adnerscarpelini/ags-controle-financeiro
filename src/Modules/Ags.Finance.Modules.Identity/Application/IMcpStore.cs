using Ags.Finance.Modules.Identity.Domain;

namespace Ags.Finance.Modules.Identity.Application;

internal interface IMcpStore
{
    Task<McpSettings> GetOrCreateSettingsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<McpConnection>> ListConnectionsAsync(CancellationToken cancellationToken);

    Task<McpConnection?> FindByExternalIdAsync(Guid externalId, CancellationToken cancellationToken);

    Task<McpConnection?> FindByTokenPrefixAsync(string tokenPrefix, CancellationToken cancellationToken);

    Task AddConnectionAsync(McpConnection connection, CancellationToken cancellationToken);

    Task RevokeAllActiveAsync(DateTimeOffset revokedAt, CancellationToken cancellationToken);

    Task RecordUseMonotonicAsync(Guid externalId, DateTimeOffset usedAt, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
