using Ags.Finance.Modules.Notifications.Application.Content;
using Ags.Finance.Modules.Notifications.Application.GenerateNotifications.Spending;
using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.Modules.Reports.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;
using DomainKind = Ags.Finance.Modules.Notifications.Domain.NotificationKind;
using Notification = Ags.Finance.Modules.Notifications.Domain.Notification;

namespace Ags.Finance.Modules.Notifications.Application.GenerateNotifications.MonthClosing;

/// <summary>
/// Fechamento do mês (#168): uma vez por mês, sobre o mês anterior. Roda em toda execução da rotina até gerar, então o app
/// desligado no dia 1 gera no dia em que subir; com a notificação do mês já gravada, não gera outra.
/// </summary>
internal sealed class MonthClosingGenerator(
    IMonthlySummaries summaries,
    IEntryCatalog entries,
    ISpendingReader reader,
    INotificationStore store,
    TimeProvider clock) : INotificationGenerator
{
    private const int PageSize = 200;

    public DomainKind Kind => DomainKind.MonthClosing;

    public async Task<Notification?> GenerateAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var current = ReferenceMonth.FromDate(today);
        if (await store.ExistsSinceAsync(Kind, current.FirstDay, cancellationToken))
        {
            return null;
        }

        var month = current.AddMonths(-1);
        var summary = await summaries.GetAsync(month, cancellationToken);
        var received = await ReceivedIncomeAsync(month, cancellationToken);
        var spending = await reader.ReadAsync(SpendingHistory.FirstDayToRead(month), month.LastDay, cancellationToken);

        var messages = new[] { MonthClosingRules.Positive(month, received, summary.Expenses), MonthClosingRules.BelowNormal(month, spending) }
            .OfType<NotificationMessage>()
            .ToList();
        if (messages.Count == 0)
        {
            return null;
        }

        var content = new NotificationContent(clock.GetUtcNow(), messages, [], new NotificationLink("/lancamentos", "Ver lançamentos"));
        var title = $"{MonthClosingRules.Capitalize(MonthClosingRules.MonthName(month))} fechou bem";
        return Notification.Create(Kind, Domain.NotificationSeverity.Positive, today, title, NotificationContentJson.Serialize(content));
    }

    /// <summary>Receitas do mês de referência já recebidas; as pendentes não entram.</summary>
    private async Task<Money> ReceivedIncomeAsync(ReferenceMonth month, CancellationToken cancellationToken)
    {
        var total = 0m;
        EntryQueryResult result;
        var page = 1;
        do
        {
            result = await entries.QueryAsync(new EntryFilter(Month: month, Kind: CategoryKind.Income, IsEffective: true, Page: page, PageSize: PageSize), cancellationToken);
            if (result.Error is not null)
            {
                throw new InvalidOperationException("A consulta de receitas foi recusada.");
            }

            total += result.Entries.Where(x => x.Kind == CategoryKind.Income && x.IsEffective).Sum(x => x.Amount.Amount);
        }
        while (page++ < result.TotalPages);

        return new Money(total);
    }
}
