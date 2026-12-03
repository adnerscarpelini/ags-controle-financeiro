using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.Web.Backup;
using Ags.Finance.Web.Hosting;

namespace Ags.Finance.Web.Notifications;

/// <summary>
/// Roda a rotina de notificações uma vez por dia, no horário de <see cref="NotificationSettings.ScheduleTime"/> (fuso de
/// negócio). Se a aplicação estava desligada no horário, roda ao subir, no mesmo dia. Durante a manutenção (restauração
/// de backup) espera e tenta no minuto seguinte. Se algum gerador falhar, tenta de novo depois de uma hora.
/// </summary>
internal sealed partial class NotificationScheduler(
    IServiceScopeFactory scopes,
    NotificationSettings settings,
    MaintenanceMode maintenance,
    TimeProvider clock,
    ILogger<NotificationScheduler> logger) : BackgroundService
{
    public static readonly TimeSpan RetryAfterFailure = TimeSpan.FromHours(1);

    private DateOnly? _lastCompleted;
    private DateTimeOffset _nextAttempt = DateTimeOffset.MinValue;

    /// <summary>Roda a rotina se ela estiver devida agora. Devolve <c>true</c> quando rodou.</summary>
    public async Task<bool> RunIfDueAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var local = clock.GetLocalNow();
        var today = DateOnly.FromDateTime(local.DateTime);
        if (_lastCompleted == today || TimeOnly.FromDateTime(local.DateTime) < settings.ScheduleTime || now < _nextAttempt || maintenance.IsActive)
        {
            return false;
        }

        await using var scope = scopes.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<INotificationRoutine>().RunAsync(cancellationToken);
        if (result.Failed.Count == 0)
        {
            _lastCompleted = today;
        }
        else
        {
            _nextAttempt = now + RetryAfterFailure;
        }

        return true;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (settings.Warning is { } warning)
        {
            InvalidSchedule(logger, warning);
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        do
        {
            try
            {
                await RunIfDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception) when (exception is Npgsql.NpgsqlException or InvalidOperationException)
            {
                OperationLog.Failed(logger, "Rotina de notificações", exception);
                _nextAttempt = clock.GetUtcNow() + RetryAfterFailure;
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Warning}")]
    private static partial void InvalidSchedule(ILogger logger, string warning);
}
