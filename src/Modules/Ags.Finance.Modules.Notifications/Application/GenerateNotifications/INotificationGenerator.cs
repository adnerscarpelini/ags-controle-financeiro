using Ags.Finance.Modules.Notifications.Domain;

namespace Ags.Finance.Modules.Notifications.Application.GenerateNotifications;

/// <summary>Gera, a partir dos Contracts dos outros módulos, a notificação de um tipo para o dia; <c>null</c> quando não há o que avisar.</summary>
internal interface INotificationGenerator
{
    NotificationKind Kind { get; }

    Task<Notification?> GenerateAsync(DateOnly today, CancellationToken cancellationToken);
}
