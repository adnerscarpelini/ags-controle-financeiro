using Ags.Finance.Modules.Invoices.Contracts;
using Ags.Finance.Modules.Notifications.Application.Content;
using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.Modules.Reports.Contracts;
using Ags.Finance.SharedKernel;
using DomainKind = Ags.Finance.Modules.Notifications.Domain.NotificationKind;
using Notification = Ags.Finance.Modules.Notifications.Domain.Notification;

namespace Ags.Finance.Modules.Notifications.Application.GenerateNotifications.DueItems;

/// <summary>
/// Vencimentos (#166): despesas e transferências pendentes fora do cartão (a agenda de pendências do Dashboard, #58) e
/// faturas com saldo a pagar (o card Faturas a pagar, #144), agrupadas em vencidas, hoje e amanhã. Não cria segunda regra:
/// só lê os Contracts que já fazem essas contas.
/// </summary>
internal sealed class DueItemsGenerator(IPendingAgenda agenda, IInvoiceCatalog invoices, TimeProvider clock) : INotificationGenerator
{
    public DomainKind Kind => DomainKind.DueItems;

    public async Task<Notification?> GenerateAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var tomorrow = today.AddDays(1);
        var items = new List<NotificationGroupItem>();

        var pending = await agenda.GetAsync(cancellationToken);
        items.AddRange(pending.Overdue.Items.Concat(pending.Upcoming.Items)
            .Where(item => !item.IsIncome && item.Date <= tomorrow)
            .Select(item => new NotificationGroupItem(item.Description, item.Date, item.Amount, item.IsTransfer ? $"Sai de {item.AccountName}" : item.AccountName)));

        foreach (var invoice in await invoices.GetPayableAsync(cancellationToken))
        {
            if (invoice.RemainingBalance.Amount <= 0
                || await invoices.GetDatesAsync(invoice.CardExternalId, invoice.Month, cancellationToken) is not { } dates
                || dates.DueDate > tomorrow)
            {
                continue;
            }

            items.Add(new NotificationGroupItem($"Fatura {invoice.CardName}", dates.DueDate, invoice.RemainingBalance, "Cartão de crédito"));
        }

        if (items.Count == 0)
        {
            return null;
        }

        var groups = new List<NotificationGroup>();
        AddGroup(groups, "Vencidas", NotificationSeverity.Critical, items.Where(x => x.Date < today));
        AddGroup(groups, "Vencem hoje", NotificationSeverity.Warning, items.Where(x => x.Date == today));
        AddGroup(groups, "Vencem amanhã", NotificationSeverity.Info, items.Where(x => x.Date == tomorrow));

        var content = new NotificationContent(clock.GetUtcNow(), [], groups, new NotificationLink("/pendentes", "Ver pendências"));
        var severity = groups.Min(group => group.Severity).ToDomain();
        return Notification.Create(Kind, severity, today, Title(groups), NotificationContentJson.Serialize(content));
    }

    private static void AddGroup(List<NotificationGroup> groups, string title, NotificationSeverity severity, IEnumerable<NotificationGroupItem> items)
    {
        var ordered = items.OrderBy(x => x.Date).ThenBy(x => x.Description, StringComparer.CurrentCulture).ToList();
        if (ordered.Count > 0)
        {
            groups.Add(new NotificationGroup(title, severity, new Money(ordered.Sum(x => x.Amount.Amount)), ordered));
        }
    }

    /// <summary>"2 vencidas e 3 vencendo hoje ou amanhã", "1 vencendo hoje", "2 vencendo amanhã".</summary>
    private static string Title(IReadOnlyList<NotificationGroup> groups)
    {
        var overdue = Count(groups, "Vencidas");
        var dueToday = Count(groups, "Vencem hoje");
        var dueTomorrow = Count(groups, "Vencem amanhã");
        var soon = (dueToday, dueTomorrow) switch
        {
            (0, 0) => null,
            (_, 0) => $"{dueToday} vencendo hoje",
            (0, _) => $"{dueTomorrow} vencendo amanhã",
            _ => $"{dueToday + dueTomorrow} vencendo hoje ou amanhã",
        };
        var late = overdue switch
        {
            0 => null,
            1 => "1 vencida",
            _ => $"{overdue} vencidas",
        };
        return late is null ? soon! : soon is null ? late : $"{late} e {soon}";
    }

    private static int Count(IReadOnlyList<NotificationGroup> groups, string title) => groups.FirstOrDefault(x => x.Title == title)?.Items.Count ?? 0;
}
