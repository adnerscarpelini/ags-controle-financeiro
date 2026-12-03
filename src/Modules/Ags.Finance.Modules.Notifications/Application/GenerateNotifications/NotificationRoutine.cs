using Ags.Finance.Modules.Notifications.Application.Content;
using Ags.Finance.Modules.Notifications.Contracts;
using Microsoft.Extensions.Logging;
using DomainKind = Ags.Finance.Modules.Notifications.Domain.NotificationKind;

namespace Ags.Finance.Modules.Notifications.Application.GenerateNotifications;

internal sealed partial class NotificationRoutine(
    IEnumerable<INotificationGenerator> generators,
    INotificationStore store,
    TimeProvider clock,
    ILogger<NotificationRoutine> logger) : INotificationRoutine
{
    public async Task<NotificationRoutineResult> RunAsync(CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var created = new List<NotificationKind>();
        var failed = new List<NotificationKind>();

        foreach (var generator in generators)
        {
            try
            {
                if (await store.ExistsAsync(generator.Kind, today, cancellationToken))
                {
                    continue;
                }

                if (await generator.GenerateAsync(today, cancellationToken) is { } notification
                    && await store.AddAsync(notification, cancellationToken))
                {
                    created.Add(generator.Kind.ToContract());
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                // Um gerador com defeito não impede os outros. A exceção vai ao log (e a diagnostics.error_records), sem dados financeiros.
                GeneratorFailed(logger, generator.Kind, exception);
                failed.Add(generator.Kind.ToContract());
            }
        }

        return new NotificationRoutineResult(today, created, failed);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Geração da notificação {Kind} falhou.")]
    private static partial void GeneratorFailed(ILogger logger, DomainKind kind, Exception exception);
}
