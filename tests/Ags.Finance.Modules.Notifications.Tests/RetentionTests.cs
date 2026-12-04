using Ags.Finance.Modules.Notifications.Application;
using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.Modules.Notifications.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using DomainKind = Ags.Finance.Modules.Notifications.Domain.NotificationKind;
using DomainNotification = Ags.Finance.Modules.Notifications.Domain.Notification;
using DomainSeverity = Ags.Finance.Modules.Notifications.Domain.NotificationSeverity;

namespace Ags.Finance.Modules.Notifications.Tests;

/// <summary>Retenção de 30 dias (#169): a rotina exclui as antigas, lidas ou não, antes de gerar as do dia.</summary>
public sealed class RetentionTests : ModulesFixture
{
    [Fact]
    public async Task NotificationsOlderThanThirtyDaysAreDeletedAndExactlyThirtyAreKept()
    {
        await AddAsync(new DateOnly(2026, 11, 2), DomainKind.DueItems);
        await AddAsync(new DateOnly(2026, 11, 3), DomainKind.DailyTips);
        await AddAsync(new DateOnly(2026, 12, 2), DomainKind.DueItems);
        Today(2026, 12, 3);

        var result = await Routine.RunAsync();

        Assert.Equal(1, result.Removed);
        Assert.False(result.CleanupFailed);
        Assert.Equal([new DateOnly(2026, 12, 2), new DateOnly(2026, 11, 3)], (await StoredAsync()).Select(x => x.ReferenceDate));
    }

    [Fact]
    public async Task AnOldUnreadNotificationIsDeletedAndLeavesTheCounter()
    {
        await AddAsync(new DateOnly(2026, 10, 1), DomainKind.DueItems);
        await AddAsync(new DateOnly(2026, 12, 1), DomainKind.DailyTips);
        Today(2026, 12, 3);

        await Routine.RunAsync();

        Assert.Single(await StoredAsync());
        Assert.Equal(1, (await Inbox.GetInboxAsync()).UnreadCount);
    }

    [Fact]
    public async Task CleanupRunsEvenWhenNothingNewIsGenerated()
    {
        await AddAsync(new DateOnly(2026, 10, 1), DomainKind.DueItems);
        Today(2026, 12, 3);

        var result = await Routine.RunAsync();

        Assert.Empty(result.Created);
        Assert.Equal(1, result.Removed);
        Assert.Empty(await StoredAsync());
    }

    private async Task AddAsync(DateOnly date, DomainKind kind)
    {
        var store = Provider.CreateScope().ServiceProvider.GetRequiredService<INotificationStore>();
        Assert.True(await store.AddAsync(DomainNotification.Create(kind, DomainSeverity.Info, date, "Antiga", "{}"), CancellationToken.None));
    }

    private Task<IReadOnlyList<DomainNotification>> StoredAsync()
        => Provider.CreateScope().ServiceProvider.GetRequiredService<INotificationStore>().ListSinceAsync(DateOnly.MinValue, CancellationToken.None);
}

/// <summary>Uma falha na limpeza é registrada e não impede a geração das notificações do dia (#169).</summary>
public sealed class RetentionFailureTests : ModulesFixture
{
    protected override IServiceCollection ConfigureServices(IServiceCollection services)
    {
        base.ConfigureServices(services);
        services.AddScoped<NotificationStoreCleanupFailure>();
        services.AddScoped<INotificationStore>(provider => provider.GetRequiredService<NotificationStoreCleanupFailure>());
        return services;
    }

    [Fact]
    public async Task AFailedCleanupDoesNotStopTheGeneration()
    {
        Today(2026, 12, 3);
        await ExpenseAsync(new DateOnly(2026, 12, 3), 50m, paid: false);

        var result = await Routine.RunAsync();

        Assert.True(result.CleanupFailed);
        Assert.False(result.Succeeded);
        Assert.Contains(NotificationKind.DueItems, result.Created);
    }
}

/// <summary>O armazenamento real, com a exclusão falhando.</summary>
internal sealed class NotificationStoreCleanupFailure(IDbContextFactory<NotificationsDbContext> factory) : INotificationStore
{
    private readonly NotificationStore _inner = new(factory);

    public Task<bool> AddAsync(DomainNotification notification, CancellationToken cancellationToken) => _inner.AddAsync(notification, cancellationToken);

    public Task<bool> ExistsAsync(DomainKind kind, DateOnly referenceDate, CancellationToken cancellationToken) => _inner.ExistsAsync(kind, referenceDate, cancellationToken);

    public Task<bool> ExistsSinceAsync(DomainKind kind, DateOnly since, CancellationToken cancellationToken) => _inner.ExistsSinceAsync(kind, since, cancellationToken);

    public Task<IReadOnlyList<DomainNotification>> ListSinceAsync(DateOnly since, CancellationToken cancellationToken) => _inner.ListSinceAsync(since, cancellationToken);

    public Task<DomainNotification?> MarkAsReadAsync(Guid externalId, DateTimeOffset now, CancellationToken cancellationToken) => _inner.MarkAsReadAsync(externalId, now, cancellationToken);

    public Task MarkAllAsReadAsync(DateTimeOffset now, CancellationToken cancellationToken) => _inner.MarkAllAsReadAsync(now, cancellationToken);

    public Task<int> DeleteBeforeAsync(DateOnly oldestKept, CancellationToken cancellationToken) => throw new InvalidOperationException("Falha simulada.");
}
