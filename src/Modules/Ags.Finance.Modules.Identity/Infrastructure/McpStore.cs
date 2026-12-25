using Ags.Finance.Modules.Identity.Application;
using Ags.Finance.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ags.Finance.Modules.Identity.Infrastructure;

internal sealed class McpStore(IdentityDbContext context) : IMcpStore
{
    public async Task<McpSettings> GetOrCreateSettingsAsync(CancellationToken cancellationToken)
    {
        var existing = await context.McpSettings.OrderBy(s => s.Id).FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var created = McpSettings.CreateDefault();
        context.McpSettings.Add(created);
        await context.SaveChangesAsync(cancellationToken);
        return created;
    }

    public async Task<IReadOnlyList<McpConnection>> ListConnectionsAsync(CancellationToken cancellationToken)
    {
        return await context.McpConnections.AsNoTracking().ToListAsync(cancellationToken);
    }

    public Task<McpConnection?> FindByExternalIdAsync(Guid externalId, CancellationToken cancellationToken)
    {
        return context.McpConnections.SingleOrDefaultAsync(c => c.ExternalId == externalId, cancellationToken);
    }

    public Task<McpConnection?> FindByTokenPrefixAsync(string tokenPrefix, CancellationToken cancellationToken)
    {
        return context.McpConnections.AsNoTracking().SingleOrDefaultAsync(c => c.TokenPrefix == tokenPrefix, cancellationToken);
    }

    public Task AddConnectionAsync(McpConnection connection, CancellationToken cancellationToken)
    {
        context.McpConnections.Add(connection);
        return Task.CompletedTask;
    }

    public async Task RevokeAllActiveAsync(DateTimeOffset revokedAt, CancellationToken cancellationToken)
    {
        var active = await context.McpConnections
            .Where(c => c.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var connection in active)
        {
            connection.Revoke(revokedAt);
        }
    }

    public async Task RecordUseMonotonicAsync(Guid externalId, DateTimeOffset usedAt, CancellationToken cancellationToken)
    {
        var utc = usedAt.ToUniversalTime();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE identity.mcp_connections
            SET "LastUsedAt" = CASE
                WHEN "LastUsedAt" IS NULL OR "LastUsedAt" < {utc} THEN {utc}
                ELSE "LastUsedAt"
            END
            WHERE "ExternalId" = {externalId}
            """,
            cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return context.SaveChangesAsync(cancellationToken);
    }
}
