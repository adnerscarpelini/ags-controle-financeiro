using Ags.Finance.Modules.Notifications.Application.Content;
using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.Modules.Notifications.Domain;

namespace Ags.Finance.Modules.Notifications.Application.ReadNotifications;

internal sealed class NotificationInboxReader(INotificationStore store, TimeProvider clock) : INotifications
{
    public async Task<NotificationInbox> GetInboxAsync(CancellationToken cancellationToken = default)
    {
        var notifications = await store.ListSinceAsync(NotificationRetention.OldestKept(Today()), cancellationToken);
        var items = notifications.Select(ToSummary).ToList();
        var unread = items.Where(item => !item.IsRead).ToList();
        return new NotificationInbox(items, unread.Count, unread.Count == 0 ? null : unread.Min(item => item.Severity));
    }

    public async Task<NotificationDetails?> OpenAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var notification = await store.MarkAsReadAsync(id, clock.GetUtcNow(), cancellationToken);
        return notification is null
            ? null
            : new NotificationDetails(ToSummary(notification), NotificationContentJson.Deserialize(notification.Content));
    }

    public Task MarkAllAsReadAsync(CancellationToken cancellationToken = default)
    {
        return store.MarkAllAsReadAsync(clock.GetUtcNow(), cancellationToken);
    }

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    private static NotificationSummary ToSummary(Notification notification) => new(
        notification.ExternalId,
        notification.Kind.ToContract(),
        notification.Severity.ToContract(),
        notification.ReferenceDate,
        notification.Title,
        notification.IsRead);
}
