using Ags.Finance.Modules.Notifications.Application.GenerateNotifications;
using Ags.Finance.Modules.Notifications.Contracts;
using Microsoft.Extensions.DependencyInjection;
using DomainKind = Ags.Finance.Modules.Notifications.Domain.NotificationKind;
using DomainNotification = Ags.Finance.Modules.Notifications.Domain.Notification;

namespace Ags.Finance.Modules.Notifications.Tests;

/// <summary>A rotina roda cada gerador isolado: a falha de um não impede os outros.</summary>
public sealed class NotificationRoutineTests : ModulesFixture
{
    protected override IServiceCollection ConfigureServices(IServiceCollection services)
    {
        // O gerador com defeito roda antes dos reais, para provar que eles continuam rodando.
        services.AddScoped<INotificationGenerator, BrokenGenerator>();
        return base.ConfigureServices(services);
    }

    [Fact]
    public async Task AFailingGeneratorDoesNotStopTheOthers()
    {
        Today(2026, 12, 3);
        await ExpenseAsync(new DateOnly(2026, 12, 3), 50m, paid: false);

        var result = await Routine.RunAsync();

        Assert.Equal([NotificationKind.MonthClosing], result.Failed);
        Assert.Contains(NotificationKind.DueItems, result.Created);
        Assert.Equal(new DateOnly(2026, 12, 3), result.Date);
    }

    [Fact]
    public async Task TheDayComesFromTheBusinessTimeZone()
    {
        // 01:30 em São Paulo de 04/12 ainda é 03/12 às 22:30 para quem olhasse a data UTC de forma errada, e vice-versa.
        Clock.Now = new DateTimeOffset(2026, 12, 4, 4, 30, 0, TimeSpan.Zero);

        var result = await Routine.RunAsync();

        Assert.Equal(new DateOnly(2026, 12, 4), result.Date);
    }

    private sealed class BrokenGenerator : INotificationGenerator
    {
        public DomainKind Kind => DomainKind.MonthClosing;

        public Task<DomainNotification?> GenerateAsync(DateOnly today, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Falha simulada.");
    }
}
