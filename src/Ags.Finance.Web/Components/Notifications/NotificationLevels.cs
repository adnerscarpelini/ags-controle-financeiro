using Ags.Finance.Modules.Notifications.Contracts;
using MudBlazor;

namespace Ags.Finance.Web.Components.Notifications;

/// <summary>Rótulo, ícone e classe de cor de cada criticidade. A cor nunca é o único sinal: sempre vem com ícone e rótulo.</summary>
internal static class NotificationLevels
{
    public static string Label(NotificationSeverity severity) => severity switch
    {
        NotificationSeverity.Critical => "Crítico",
        NotificationSeverity.Warning => "Alerta",
        NotificationSeverity.Info => "Dica",
        NotificationSeverity.Positive => "Positivo",
        _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, null),
    };

    public static string Icon(NotificationSeverity severity) => severity switch
    {
        NotificationSeverity.Critical => Icons.Material.Outlined.ReportProblem,
        NotificationSeverity.Warning => Icons.Material.Outlined.ErrorOutline,
        NotificationSeverity.Info => Icons.Material.Outlined.Lightbulb,
        NotificationSeverity.Positive => Icons.Material.Outlined.CheckCircle,
        _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, null),
    };

    /// <summary>Classe CSS com a cor do nível (tokens Expense, Warning, Info e Income).</summary>
    public static string CssClass(NotificationSeverity severity) => severity switch
    {
        NotificationSeverity.Critical => "level-critical",
        NotificationSeverity.Warning => "level-warning",
        NotificationSeverity.Info => "level-info",
        NotificationSeverity.Positive => "level-positive",
        _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, null),
    };
}
