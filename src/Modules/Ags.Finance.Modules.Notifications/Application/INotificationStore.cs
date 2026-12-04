using Ags.Finance.Modules.Notifications.Domain;

namespace Ags.Finance.Modules.Notifications.Application;

/// <summary>Fronteira de persistência das notificações.</summary>
internal interface INotificationStore
{
    /// <summary>Grava a notificação. Devolve <c>false</c>, sem gravar, quando já existe uma do mesmo tipo no mesmo dia.</summary>
    Task<bool> AddAsync(Notification notification, CancellationToken cancellationToken);

    /// <summary>Indica se já existe a notificação do tipo no dia.</summary>
    Task<bool> ExistsAsync(NotificationKind kind, DateOnly referenceDate, CancellationToken cancellationToken);

    /// <summary>Indica se já existe a notificação do tipo com data de referência a partir de <paramref name="since"/>.</summary>
    Task<bool> ExistsSinceAsync(NotificationKind kind, DateOnly since, CancellationToken cancellationToken);

    /// <summary>Notificações com data de referência a partir de <paramref name="since"/>, das mais recentes para as mais antigas.</summary>
    Task<IReadOnlyList<Notification>> ListSinceAsync(DateOnly since, CancellationToken cancellationToken);

    /// <summary>Marca a notificação como lida (se ainda não estava) e a devolve; <c>null</c> se ela não existe.</summary>
    Task<Notification?> MarkAsReadAsync(Guid externalId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Marca como lidas todas as não lidas.</summary>
    Task MarkAllAsReadAsync(DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Exclui de vez as notificações com data de referência anterior a <paramref name="oldestKept"/>, lidas ou não.</summary>
    Task<int> DeleteBeforeAsync(DateOnly oldestKept, CancellationToken cancellationToken);
}
