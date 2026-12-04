using Ags.Finance.Modules.Notifications.Application;
using Ags.Finance.Modules.Notifications.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ags.Finance.Modules.Notifications.Infrastructure;

internal sealed class NotificationStore(IDbContextFactory<NotificationsDbContext> factory) : INotificationStore
{
    public async Task<bool> AddAsync(Notification notification, CancellationToken cancellationToken)
    {
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        if (await context.Set<Notification>().AnyAsync(x => x.Kind == notification.Kind && x.ReferenceDate == notification.ReferenceDate, cancellationToken))
        {
            return false;
        }

        context.Add(notification);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Outra execução gravou a do mesmo dia entre a consulta e a gravação: o índice único decide.
            return false;
        }
    }

    public async Task<bool> ExistsAsync(NotificationKind kind, DateOnly referenceDate, CancellationToken cancellationToken)
    {
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        return await context.Set<Notification>().AnyAsync(x => x.Kind == kind && x.ReferenceDate == referenceDate, cancellationToken);
    }

    public async Task<bool> ExistsSinceAsync(NotificationKind kind, DateOnly since, CancellationToken cancellationToken)
    {
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        return await context.Set<Notification>().AnyAsync(x => x.Kind == kind && x.ReferenceDate >= since, cancellationToken);
    }

    public async Task<IReadOnlyList<Notification>> ListSinceAsync(DateOnly since, CancellationToken cancellationToken)
    {
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        return await context.Set<Notification>().AsNoTracking()
            .Where(x => x.ReferenceDate >= since)
            .OrderByDescending(x => x.ReferenceDate).ThenByDescending(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<Notification?> MarkAsReadAsync(Guid externalId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var notification = await context.Set<Notification>().SingleOrDefaultAsync(x => x.ExternalId == externalId, cancellationToken);
        if (notification is not null && notification.MarkAsRead(now))
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        return notification;
    }

    public async Task MarkAllAsReadAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        await context.Set<Notification>()
            .Where(x => x.ReadAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.ReadAt, now).SetProperty(x => x.UpdatedAt, now), cancellationToken);
    }

    public async Task<int> DeleteBeforeAsync(DateOnly oldestKept, CancellationToken cancellationToken)
    {
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        return await context.Set<Notification>().Where(x => x.ReferenceDate < oldestKept).ExecuteDeleteAsync(cancellationToken);
    }
}
