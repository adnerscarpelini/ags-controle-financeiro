using Ags.Finance.Modules.Notifications.Domain;
using PublicKind = Ags.Finance.Modules.Notifications.Contracts.NotificationKind;
using PublicSeverity = Ags.Finance.Modules.Notifications.Contracts.NotificationSeverity;

namespace Ags.Finance.Modules.Notifications.Application.Content;

/// <summary>Converte os tipos do domínio nos espelhos públicos dos Contracts (mesmos nomes e valores).</summary>
internal static class NotificationMapping
{
    public static PublicKind ToContract(this NotificationKind kind) => kind switch
    {
        NotificationKind.DueItems => PublicKind.DueItems,
        NotificationKind.DailyTips => PublicKind.DailyTips,
        NotificationKind.MonthClosing => PublicKind.MonthClosing,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static PublicSeverity ToContract(this NotificationSeverity severity) => severity switch
    {
        NotificationSeverity.Critical => PublicSeverity.Critical,
        NotificationSeverity.Warning => PublicSeverity.Warning,
        NotificationSeverity.Info => PublicSeverity.Info,
        NotificationSeverity.Positive => PublicSeverity.Positive,
        _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, null),
    };

    public static NotificationSeverity ToDomain(this PublicSeverity severity) => severity switch
    {
        PublicSeverity.Critical => NotificationSeverity.Critical,
        PublicSeverity.Warning => NotificationSeverity.Warning,
        PublicSeverity.Info => NotificationSeverity.Info,
        PublicSeverity.Positive => NotificationSeverity.Positive,
        _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, null),
    };
}
