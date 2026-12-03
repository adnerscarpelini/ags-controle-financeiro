using Ags.Finance.Modules.Notifications.Application;
using Ags.Finance.Modules.Notifications.Application.Content;
using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.SharedKernel;
using Ags.Finance.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using DomainKind = Ags.Finance.Modules.Notifications.Domain.NotificationKind;
using DomainNotification = Ags.Finance.Modules.Notifications.Domain.Notification;
using DomainSeverity = Ags.Finance.Modules.Notifications.Domain.NotificationSeverity;

namespace Ags.Finance.Modules.Notifications.Tests;

public sealed class NotificationInboxTests : IAsyncLifetime
{
    private static readonly DateOnly s_today = new(2026, 12, 3);

    private readonly TestClock _clock = TestClock.At(s_today);
    private PostgresTestDatabase? _database;
    private ServiceProvider? _provider;

    private ServiceProvider Provider => _provider ?? throw new InvalidOperationException("Fixture not initialized.");

    private INotifications Inbox => Provider.CreateScope().ServiceProvider.GetRequiredService<INotifications>();

    public async Task InitializeAsync()
    {
        _database = await PostgresTestDatabase.CreateAsync();
        _provider = new ServiceCollection().AddSingleton<TimeProvider>(_clock).AddNotificationsModule(_database.ConnectionString).BuildServiceProvider();
        await _provider.MigrateNotificationsModuleAsync();
    }

    public async Task DisposeAsync()
    {
        if (_provider is not null)
        {
            await _provider.DisposeAsync();
        }

        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    [Fact]
    public async Task ThreeUnreadNotificationsAreCounted()
    {
        await AddAsync(DomainKind.DueItems, DomainSeverity.Info, s_today);
        await AddAsync(DomainKind.DailyTips, DomainSeverity.Info, s_today);
        await AddAsync(DomainKind.DueItems, DomainSeverity.Info, s_today.AddDays(-1));

        var inbox = await Inbox.GetInboxAsync();

        Assert.Equal(3, inbox.UnreadCount);
    }

    [Fact]
    public async Task TheHighestUnreadSeverityColorsTheCounter()
    {
        await AddAsync(DomainKind.DueItems, DomainSeverity.Critical, s_today);
        await AddAsync(DomainKind.DailyTips, DomainSeverity.Info, s_today);
        await AddAsync(DomainKind.DailyTips, DomainSeverity.Info, s_today.AddDays(-1));

        Assert.Equal(NotificationSeverity.Critical, (await Inbox.GetInboxAsync()).HighestUnreadSeverity);
    }

    [Fact]
    public async Task OnlyTipsUnreadGiveTheInfoSeverity()
    {
        await AddAsync(DomainKind.DailyTips, DomainSeverity.Info, s_today);
        var read = await AddAsync(DomainKind.DueItems, DomainSeverity.Critical, s_today);
        await Inbox.OpenAsync(read);

        Assert.Equal(NotificationSeverity.Info, (await Inbox.GetInboxAsync()).HighestUnreadSeverity);
    }

    [Fact]
    public async Task WithoutUnreadThereIsNoCounter()
    {
        var id = await AddAsync(DomainKind.DailyTips, DomainSeverity.Info, s_today);
        await Inbox.OpenAsync(id);

        var inbox = await Inbox.GetInboxAsync();

        Assert.Equal(0, inbox.UnreadCount);
        Assert.Null(inbox.HighestUnreadSeverity);
        Assert.Single(inbox.Items);
    }

    [Fact]
    public async Task TheListShowsTheLastThirtyDaysNewestFirst()
    {
        await AddAsync(DomainKind.DueItems, DomainSeverity.Info, s_today.AddDays(-10));
        await AddAsync(DomainKind.DueItems, DomainSeverity.Info, s_today.AddDays(-2));
        await AddAsync(DomainKind.DueItems, DomainSeverity.Info, s_today.AddDays(-30));
        await AddAsync(DomainKind.DueItems, DomainSeverity.Critical, s_today.AddDays(-31));

        var inbox = await Inbox.GetInboxAsync();

        Assert.Equal([s_today.AddDays(-2), s_today.AddDays(-10), s_today.AddDays(-30)], inbox.Items.Select(x => x.ReferenceDate));
        Assert.Equal(3, inbox.UnreadCount);
        Assert.Equal(NotificationSeverity.Info, inbox.HighestUnreadSeverity);
    }

    [Fact]
    public async Task OpeningAnUnreadNotificationMarksItAsReadAndReturnsItsContent()
    {
        var content = new NotificationContent(
            _clock.Now,
            [new NotificationMessage(NotificationSeverity.Info, [NotificationTextPart.Of("Gaste até "), NotificationTextPart.Of(new Money(250m)), NotificationTextPart.Of(" por dia.")])],
            [new NotificationGroup("Vencidas", NotificationSeverity.Critical, new Money(120.5m), [new NotificationGroupItem("Luz", s_today.AddDays(-1), new Money(120.5m), "Conta Corrente")])],
            new NotificationLink("/pendentes", "Ver pendências"));
        var id = await AddAsync(DomainKind.DueItems, DomainSeverity.Critical, s_today, NotificationContentJson.Serialize(content));

        var details = await Inbox.OpenAsync(id);

        Assert.NotNull(details);
        Assert.True(details.Summary.IsRead);
        Assert.Equal(content.GeneratedAt, details.Content.GeneratedAt);
        Assert.Equal(new Money(250m), details.Content.Messages[0].Parts[1].Amount);
        Assert.Equal("Gaste até ", details.Content.Messages[0].Parts[0].Text);
        var group = Assert.Single(details.Content.Groups);
        Assert.Equal(new Money(120.5m), group.Total);
        Assert.Equal("Conta Corrente", group.Items[0].Detail);
        Assert.Equal(new NotificationLink("/pendentes", "Ver pendências"), details.Content.Link);
        Assert.Equal(0, (await Inbox.GetInboxAsync()).UnreadCount);
    }

    [Fact]
    public async Task OpeningAnAlreadyReadNotificationChangesNothing()
    {
        var id = await AddAsync(DomainKind.DueItems, DomainSeverity.Info, s_today);
        await Inbox.OpenAsync(id);
        var firstRead = await ReadAtAsync();

        _clock.Now = _clock.Now.AddHours(2);
        var details = await Inbox.OpenAsync(id);

        Assert.NotNull(details);
        Assert.Equal(firstRead, await ReadAtAsync());
    }

    [Fact]
    public async Task OpeningAMissingNotificationReturnsNull()
    {
        Assert.Null(await Inbox.OpenAsync(Guid.CreateVersion7()));
    }

    [Fact]
    public async Task MarkingAllAsReadClearsTheCounter()
    {
        await AddAsync(DomainKind.DueItems, DomainSeverity.Critical, s_today);
        await AddAsync(DomainKind.DailyTips, DomainSeverity.Info, s_today);

        await Inbox.MarkAllAsReadAsync();

        var inbox = await Inbox.GetInboxAsync();
        Assert.Equal(0, inbox.UnreadCount);
        Assert.All(inbox.Items, item => Assert.True(item.IsRead));
    }

    [Fact]
    public async Task UnreadableContentStillOpens()
    {
        var id = await AddAsync(DomainKind.DueItems, DomainSeverity.Info, s_today, """{"version":1,"groups":"wrong"}""");

        var details = await Inbox.OpenAsync(id);

        Assert.NotNull(details);
        Assert.Empty(details.Content.Groups);
    }

    private async Task<Guid> AddAsync(DomainKind kind, DomainSeverity severity, DateOnly date, string content = "{}")
    {
        var notification = DomainNotification.Create(kind, severity, date, "Título", content);
        var store = Provider.CreateScope().ServiceProvider.GetRequiredService<INotificationStore>();
        Assert.True(await store.AddAsync(notification, CancellationToken.None));
        return notification.ExternalId;
    }

    private async Task<string> ReadAtAsync()
    {
        return await (_database ?? throw new InvalidOperationException()).ScalarAsync("""SELECT "ReadAt" FROM notifications.notifications""");
    }
}
