using Ags.Finance.Modules.Notifications.Contracts;

namespace Ags.Finance.Modules.Notifications.Application.GenerateNotifications.DailyTips;

/// <summary>Uma dica que disparou: a regra, a criticidade e o texto, com os valores como números.</summary>
internal sealed record DailyTip(DailyTipRule Rule, NotificationSeverity Severity, IReadOnlyList<NotificationTextPart> Parts);

internal enum DailyTipRule
{
    CategoryAboveNormal,
    MonthPace,
    FixedBillAboveNormal,
}
