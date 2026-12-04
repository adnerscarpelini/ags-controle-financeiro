using Ags.Finance.Modules.Notifications.Application.Content;
using Ags.Finance.Modules.Notifications.Application.GenerateNotifications.Spending;
using Ags.Finance.Modules.Notifications.Contracts;
using DomainKind = Ags.Finance.Modules.Notifications.Domain.NotificationKind;
using Notification = Ags.Finance.Modules.Notifications.Domain.Notification;

namespace Ags.Finance.Modules.Notifications.Application.GenerateNotifications.DailyTips;

/// <summary>
/// Dicas do dia (#167): lê as despesas até o fim do mês atual (uma conta paga ontem pode ter data futura) e aplica
/// <see cref="DailyTipRules"/>. Sem dica, não cria notificação.
/// </summary>
internal sealed class DailyTipsGenerator(ISpendingReader reader, TimeProvider clock) : INotificationGenerator
{
    public DomainKind Kind => DomainKind.DailyTips;

    public async Task<Notification?> GenerateAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var lastDay = new DateOnly(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month));
        var spending = await reader.ReadAsync(DailyTipRules.FirstDayToRead(today), lastDay, cancellationToken);
        var tips = DailyTipRules.Evaluate(today, spending);
        if (tips.Count == 0)
        {
            return null;
        }

        var messages = tips.Select(tip => new NotificationMessage(tip.Severity, tip.Parts)).ToList();
        var content = new NotificationContent(clock.GetUtcNow(), messages, [], new NotificationLink("/lancamentos", "Ver lançamentos"));
        var severity = tips.Min(tip => tip.Severity).ToDomain();
        var title = tips.Count == 1 ? "1 dica para economizar" : $"{tips.Count} dicas para economizar";
        return Notification.Create(Kind, severity, today, title, NotificationContentJson.Serialize(content));
    }
}
