namespace Ags.Finance.Modules.Notifications.Contracts;

/// <summary>Leitura das notificações do sino: lista dos últimos dias, abertura (que marca como lida) e leitura em lote.</summary>
public interface INotifications
{
    /// <summary>Notificações dos últimos <see cref="NotificationRetention.Days"/> dias, das mais recentes para as mais antigas.</summary>
    Task<NotificationInbox> GetInboxAsync(CancellationToken cancellationToken = default);

    /// <summary>Abre a notificação e a marca como lida. Devolve <c>null</c> quando ela não existe mais.</summary>
    Task<NotificationDetails?> OpenAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Marca como lidas todas as notificações ainda não lidas.</summary>
    Task MarkAllAsReadAsync(CancellationToken cancellationToken = default);
}

/// <summary>Quanto tempo as notificações ficam guardadas e aparecem no sino.</summary>
public static class NotificationRetention
{
    public const int Days = 30;

    /// <summary>Data de referência mais antiga mantida: a de exatamente <see cref="Days"/> dias atrás ainda fica.</summary>
    public static DateOnly OldestKept(DateOnly today) => today.AddDays(-Days);
}

/// <param name="UnreadCount">Não lidas dentro do período exibido.</param>
/// <param name="HighestUnreadSeverity">Criticidade mais grave entre as não lidas; <c>null</c> sem não lidas.</param>
public sealed record NotificationInbox(IReadOnlyList<NotificationSummary> Items, int UnreadCount, NotificationSeverity? HighestUnreadSeverity)
{
    public static NotificationInbox Empty { get; } = new([], 0, null);
}

public sealed record NotificationSummary(Guid Id, NotificationKind Kind, NotificationSeverity Severity, DateOnly ReferenceDate, string Title, bool IsRead);

public sealed record NotificationDetails(NotificationSummary Summary, NotificationContent Content);
