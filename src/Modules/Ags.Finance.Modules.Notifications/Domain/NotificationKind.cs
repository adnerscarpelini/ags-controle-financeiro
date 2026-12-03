namespace Ags.Finance.Modules.Notifications.Domain;

/// <summary>Tipo da notificação. Gravado como texto: um tipo novo entra sem mudar a tabela.</summary>
internal enum NotificationKind
{
    /// <summary>Pendências e faturas vencidas, que vencem hoje ou amanhã (#166).</summary>
    DueItems,

    /// <summary>Dicas de economia calculadas sobre o histórico (#167).</summary>
    DailyTips,

    /// <summary>Reconhecimento do mês anterior fechado bem (#168).</summary>
    MonthClosing,
}
