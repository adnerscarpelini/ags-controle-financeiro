using Ags.Finance.Modules.Notifications.Domain;

namespace Ags.Finance.Modules.Notifications.Application;

/// <summary>Fronteira de persistência das notificações.</summary>
internal interface INotificationStore
{
    /// <summary>Grava a notificação. Devolve <c>false</c>, sem gravar, quando já existe uma do mesmo tipo no mesmo dia.</summary>
    Task<bool> AddAsync(Notification notification, CancellationToken cancellationToken);

    /// <summary>Notificações com data de referência a partir de <paramref name="since"/>, das mais recentes para as mais antigas.</summary>
    Task<IReadOnlyList<Notification>> ListSinceAsync(DateOnly since, CancellationToken cancellationToken);
}
