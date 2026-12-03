namespace Ags.Finance.Modules.Notifications.Contracts;

/// <summary>Tipo da notificação, espelho público do tipo do domínio.</summary>
public enum NotificationKind
{
    /// <summary>Pendências e faturas vencidas, que vencem hoje ou amanhã (#166).</summary>
    DueItems,

    /// <summary>Dicas de economia calculadas sobre o histórico (#167).</summary>
    DailyTips,

    /// <summary>Reconhecimento do mês anterior fechado bem (#168).</summary>
    MonthClosing,
}
