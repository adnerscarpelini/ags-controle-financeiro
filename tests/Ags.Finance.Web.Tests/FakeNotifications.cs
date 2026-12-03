using Ags.Finance.Modules.Notifications.Contracts;

namespace Ags.Finance.Web.Tests;

/// <summary>Notificações em memória para os testes de interface: abrir marca como lida, como no módulo.</summary>
internal sealed class FakeNotifications : INotifications
{
    private readonly List<(NotificationSummary Summary, NotificationContent Content)> _items = [];

    public int OpenCount { get; private set; }

    public FakeNotifications Add(NotificationSeverity severity, DateOnly date, string title, NotificationContent? content = null, bool isRead = false)
    {
        _items.Add((new NotificationSummary(Guid.CreateVersion7(), NotificationKind.DueItems, severity, date, title, isRead), content ?? NotificationContent.Empty));
        return this;
    }

    public Task<NotificationInbox> GetInboxAsync(CancellationToken cancellationToken = default)
    {
        var items = _items.Select(x => x.Summary).OrderByDescending(x => x.ReferenceDate).ToList();
        var unread = items.Where(x => !x.IsRead).ToList();
        return Task.FromResult(new NotificationInbox(items, unread.Count, unread.Count == 0 ? null : unread.Min(x => x.Severity)));
    }

    public Task<NotificationDetails?> OpenAsync(Guid id, CancellationToken cancellationToken = default)
    {
        OpenCount++;
        var index = _items.FindIndex(x => x.Summary.Id == id);
        if (index < 0)
        {
            return Task.FromResult<NotificationDetails?>(null);
        }

        var item = _items[index] = (_items[index].Summary with { IsRead = true }, _items[index].Content);
        return Task.FromResult<NotificationDetails?>(new NotificationDetails(item.Summary, item.Content));
    }

    public Task MarkAllAsReadAsync(CancellationToken cancellationToken = default)
    {
        for (var i = 0; i < _items.Count; i++)
        {
            _items[i] = (_items[i].Summary with { IsRead = true }, _items[i].Content);
        }

        return Task.CompletedTask;
    }
}
