namespace Ags.Finance.Modules.Notifications.Domain;

/// <summary>
/// Aviso gerado pelo aplicativo para o usuário ler no sino. É a foto do momento da geração: depois de criado, só
/// muda o estado de leitura. O conteúdo é JSON estruturado (nunca HTML), desenhado pela interface conforme o tipo.
/// </summary>
internal sealed class Notification : Entity
{
    public const int TitleMaxLength = 200;

    private Notification()
    {
        Title = string.Empty;
        Content = "{}";
    }

    private Notification(NotificationKind kind, NotificationSeverity severity, DateOnly referenceDate, string title, string content)
    {
        Kind = kind;
        Severity = severity;
        ReferenceDate = referenceDate;
        Title = title;
        Content = content;
    }

    public NotificationKind Kind { get; private set; }

    public NotificationSeverity Severity { get; private set; }

    /// <summary>Dia a que a notificação se refere. Há no máximo uma de cada tipo por dia.</summary>
    public DateOnly ReferenceDate { get; private set; }

    public string Title { get; private set; }

    /// <summary>Conteúdo estruturado em JSON, com versão própria de cada tipo.</summary>
    public string Content { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public bool IsRead => ReadAt is not null;

    public static Notification Create(NotificationKind kind, NotificationSeverity severity, DateOnly referenceDate, string title, string content)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Tipo de notificação desconhecido.");
        }

        if (!Enum.IsDefined(severity))
        {
            throw new ArgumentOutOfRangeException(nameof(severity), severity, "Criticidade desconhecida.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        var trimmed = title.Trim();
        if (trimmed.Length > TitleMaxLength)
        {
            throw new ArgumentException($"O título tem no máximo {TitleMaxLength} caracteres.", nameof(title));
        }

        return new Notification(kind, severity, referenceDate, trimmed, content);
    }

    /// <summary>Marca como lida. Ler de novo uma notificação já lida não muda nada.</summary>
    public bool MarkAsRead(DateTimeOffset now)
    {
        if (ReadAt is not null)
        {
            return false;
        }

        ReadAt = now;
        return true;
    }
}
