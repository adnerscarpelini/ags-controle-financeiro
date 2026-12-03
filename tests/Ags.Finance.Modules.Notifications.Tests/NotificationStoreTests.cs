using Ags.Finance.Modules.Notifications.Application;
using Ags.Finance.Modules.Notifications.Domain;
using Ags.Finance.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace Ags.Finance.Modules.Notifications.Tests;

public sealed class NotificationStoreTests : IAsyncLifetime
{
    private static readonly DateOnly s_today = new(2026, 12, 3);

    private PostgresTestDatabase? _database;
    private ServiceProvider? _provider;

    private PostgresTestDatabase Database => _database ?? throw new InvalidOperationException("Fixture not initialized.");

    private ServiceProvider Provider => _provider ?? throw new InvalidOperationException("Fixture not initialized.");

    public async Task InitializeAsync()
    {
        _database = await PostgresTestDatabase.CreateAsync();
        _provider = new ServiceCollection().AddNotificationsModule(_database.ConnectionString).BuildServiceProvider();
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
    public async Task ANotificationIsStoredWithItsContentAsJsonbAndReadBack()
    {
        var store = Provider.CreateScope().ServiceProvider.GetRequiredService<INotificationStore>();
        var notification = Notification.Create(NotificationKind.DueItems, NotificationSeverity.Critical, s_today, "1 vencida", """{"version":1,"items":[{"amountCents":12345}]}""");

        Assert.True(await store.AddAsync(notification, CancellationToken.None));

        var stored = Assert.Single(await store.ListSinceAsync(s_today, CancellationToken.None));
        Assert.Equal(NotificationKind.DueItems, stored.Kind);
        Assert.Equal(NotificationSeverity.Critical, stored.Severity);
        Assert.Equal("1 vencida", stored.Title);
        Assert.Null(stored.ReadAt);
        Assert.Equal("jsonb", await Database.ScalarAsync("SELECT data_type FROM information_schema.columns WHERE table_schema = 'notifications' AND column_name = 'Content'"));
        Assert.Equal("12345", await Database.ScalarAsync("""SELECT "Content"->'items'->0->>'amountCents' FROM notifications.notifications"""));
        Assert.Equal("Critical", await Database.ScalarAsync("""SELECT "Severity" FROM notifications.notifications"""));
    }

    [Fact]
    public async Task ASecondNotificationOfTheSameKindAndDayIsRefused()
    {
        var store = Provider.CreateScope().ServiceProvider.GetRequiredService<INotificationStore>();

        Assert.True(await store.AddAsync(Notification.Create(NotificationKind.DailyTips, NotificationSeverity.Info, s_today, "Dicas", "{}"), CancellationToken.None));
        Assert.False(await store.AddAsync(Notification.Create(NotificationKind.DailyTips, NotificationSeverity.Warning, s_today, "Outra", "{}"), CancellationToken.None));

        Assert.Equal("1", await Database.ScalarAsync("SELECT COUNT(*) FROM notifications.notifications"));
    }

    [Fact]
    public async Task OtherKindsOrOtherDaysAreAccepted()
    {
        var store = Provider.CreateScope().ServiceProvider.GetRequiredService<INotificationStore>();

        Assert.True(await store.AddAsync(Notification.Create(NotificationKind.DailyTips, NotificationSeverity.Info, s_today, "Dicas", "{}"), CancellationToken.None));
        Assert.True(await store.AddAsync(Notification.Create(NotificationKind.DueItems, NotificationSeverity.Info, s_today, "Vencimentos", "{}"), CancellationToken.None));
        Assert.True(await store.AddAsync(Notification.Create(NotificationKind.DailyTips, NotificationSeverity.Info, s_today.AddDays(-1), "Dicas", "{}"), CancellationToken.None));

        var list = await store.ListSinceAsync(s_today.AddDays(-1), CancellationToken.None);
        Assert.Equal(3, list.Count);
        Assert.Equal(s_today.AddDays(-1), list[^1].ReferenceDate);
    }

    [Fact]
    public async Task TheDatabaseRejectsADuplicateEvenWithoutTheStoreCheck()
    {
        await Database.ExecuteAsync("""
            INSERT INTO notifications.notifications ("ExternalId", "CreatedAt", "UpdatedAt", "Kind", "Severity", "ReferenceDate", "Title", "Content")
            VALUES (gen_random_uuid(), now(), now(), 'DueItems', 'Info', '2026-12-03', 'A', '{}')
            """);

        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => Database.ExecuteAsync("""
            INSERT INTO notifications.notifications ("ExternalId", "CreatedAt", "UpdatedAt", "Kind", "Severity", "ReferenceDate", "Title", "Content")
            VALUES (gen_random_uuid(), now(), now(), 'DueItems', 'Warning', '2026-12-03', 'B', '{}')
            """));
    }
}
