using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.Web.Backup;
using Ags.Finance.Web.Notifications;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ags.Finance.Web.Tests;

/// <summary>Rotina diária das notificações (#166, #169): horário, recuperação ao subir, manutenção e nova tentativa.</summary>
public sealed class NotificationSchedulerTests
{
    private static readonly TimeZoneInfo s_zone = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    private readonly MovableClock _clock = new();
    private readonly FakeRoutine _routine = new();
    private readonly MaintenanceMode _maintenance = new();

    [Fact]
    public async Task BeforeTheScheduledTimeTheRoutineDoesNotRun()
    {
        var scheduler = Scheduler();
        _clock.SetLocal(2026, 12, 3, 2, 59);

        Assert.False(await scheduler.RunIfDueAsync(CancellationToken.None));
        Assert.Equal(0, _routine.Runs);
    }

    [Fact]
    public async Task AtTheScheduledTimeItRunsOnceADay()
    {
        var scheduler = Scheduler();
        _clock.SetLocal(2026, 12, 3, 3, 0);

        Assert.True(await scheduler.RunIfDueAsync(CancellationToken.None));
        _clock.SetLocal(2026, 12, 3, 9, 0);
        Assert.False(await scheduler.RunIfDueAsync(CancellationToken.None));
        _clock.SetLocal(2026, 12, 4, 3, 1);
        Assert.True(await scheduler.RunIfDueAsync(CancellationToken.None));

        Assert.Equal(2, _routine.Runs);
    }

    [Fact]
    public async Task WhenTheAppStartsAfterTheScheduledTimeItRunsRightAway()
    {
        _clock.SetLocal(2026, 12, 3, 8, 0);

        Assert.True(await Scheduler().RunIfDueAsync(CancellationToken.None));
    }

    [Fact]
    public async Task DuringMaintenanceItWaitsAndRunsWhenItEnds()
    {
        var scheduler = Scheduler();
        _clock.SetLocal(2026, 12, 3, 3, 0);
        Assert.True(_maintenance.TryEnter());

        Assert.False(await scheduler.RunIfDueAsync(CancellationToken.None));
        _maintenance.Exit();
        _clock.SetLocal(2026, 12, 3, 3, 1);

        Assert.True(await scheduler.RunIfDueAsync(CancellationToken.None));
    }

    [Fact]
    public async Task AFailedGeneratorIsRetriedAfterAnHour()
    {
        var scheduler = Scheduler();
        _clock.SetLocal(2026, 12, 3, 3, 0);
        _routine.Failed = [NotificationKind.DueItems];
        Assert.True(await scheduler.RunIfDueAsync(CancellationToken.None));

        _clock.SetLocal(2026, 12, 3, 3, 30);
        Assert.False(await scheduler.RunIfDueAsync(CancellationToken.None));
        _routine.Failed = [];
        _clock.SetLocal(2026, 12, 3, 4, 0);
        Assert.True(await scheduler.RunIfDueAsync(CancellationToken.None));
        _clock.SetLocal(2026, 12, 3, 5, 0);
        Assert.False(await scheduler.RunIfDueAsync(CancellationToken.None));
    }

    [Fact]
    public async Task AFailedCleanupIsRetriedAfterAnHour()
    {
        var scheduler = Scheduler();
        _clock.SetLocal(2026, 12, 3, 3, 0);
        _routine.CleanupFailed = true;
        Assert.True(await scheduler.RunIfDueAsync(CancellationToken.None));

        _clock.SetLocal(2026, 12, 3, 3, 30);
        Assert.False(await scheduler.RunIfDueAsync(CancellationToken.None));
        _routine.CleanupFailed = false;
        _clock.SetLocal(2026, 12, 3, 4, 0);
        Assert.True(await scheduler.RunIfDueAsync(CancellationToken.None));
        Assert.Equal(2, _routine.Runs);
    }

    [Fact]
    public async Task AConfiguredTimeIsRespected()
    {
        var scheduler = Scheduler(new NotificationSettings(new TimeOnly(6, 30)));
        _clock.SetLocal(2026, 12, 3, 6, 0);

        Assert.False(await scheduler.RunIfDueAsync(CancellationToken.None));
        _clock.SetLocal(2026, 12, 3, 6, 30);
        Assert.True(await scheduler.RunIfDueAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData(null, "03:00", false)]
    [InlineData("", "03:00", false)]
    [InlineData("04:15", "04:15", false)]
    [InlineData("25:00", "03:00", true)]
    [InlineData("3h", "03:00", true)]
    public void TheScheduleTimeComesFromTheConfigurationAndFallsBackTo3Am(string? configured, string expected, bool warns)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Notifications:ScheduleTime"] = configured }).Build();

        var settings = NotificationSettings.FromConfiguration(configuration);

        Assert.Equal(TimeOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), settings.ScheduleTime);
        Assert.Equal(warns, settings.Warning is not null);
    }

    private NotificationScheduler Scheduler(NotificationSettings? settings = null)
    {
        var services = new ServiceCollection().AddSingleton<INotificationRoutine>(_routine).BuildServiceProvider();
        return new NotificationScheduler(services.GetRequiredService<IServiceScopeFactory>(), settings ?? new NotificationSettings(NotificationSettings.DefaultTime),
            _maintenance, _clock, NullLogger<NotificationScheduler>.Instance);
    }

    private sealed class MovableClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UnixEpoch;

        public override TimeZoneInfo LocalTimeZone => s_zone;

        public override DateTimeOffset GetUtcNow() => _now;

        public void SetLocal(int year, int month, int day, int hour, int minute)
        {
            var local = new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified);
            _now = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, s_zone), TimeSpan.Zero);
        }
    }

    private sealed class FakeRoutine : INotificationRoutine
    {
        public int Runs { get; private set; }

        public IReadOnlyList<NotificationKind> Failed { get; set; } = [];

        public bool CleanupFailed { get; set; }

        public Task<NotificationRoutineResult> RunAsync(CancellationToken cancellationToken = default)
        {
            Runs++;
            return Task.FromResult(new NotificationRoutineResult(DateOnly.MinValue, [], Failed, CleanupFailed: CleanupFailed));
        }
    }
}
