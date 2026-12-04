using Ags.Finance.Modules.Notifications.Application.GenerateNotifications.Spending;
using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Notifications.Application.GenerateNotifications.DailyTips;

/// <summary>
/// As três regras das dicas do dia (#167), puras: recebem o dia da rotina e as despesas lidas e devolvem as dicas que
/// dispararam. Os dados vão até ontem; as regras 1 e 2 só valem a partir do dia 6 do mês.
/// </summary>
internal static class DailyTipRules
{
    public const int FirstDayForPace = 6;
    public const int MaxCategoryTips = 2;

    /// <summary>Primeiro dia que as regras precisam ler, inclusive o histórico da regra 3 no dia 1 do mês.</summary>
    public static DateOnly FirstDayToRead(DateOnly today)
        => SpendingHistory.FirstDayToRead(ReferenceMonth.FromDate(today.AddDays(-1)));

    public static IReadOnlyList<DailyTip> Evaluate(DateOnly today, IReadOnlyList<Spending.Spending> spending)
    {
        var tips = new List<DailyTip>();
        var month = SpendingHistory.Of(ReferenceMonth.FromDate(today), spending);
        if (today.Day >= FirstDayForPace && month.IsEnough)
        {
            var throughDay = today.Day - 1;
            tips.AddRange(CategoriesAboveNormal(month, throughDay));
            if (MonthPace(month, today, throughDay) is { } pace)
            {
                tips.Add(pace);
            }
        }

        tips.AddRange(FixedBillsAboveNormal(today.AddDays(-1), spending));
        return tips;
    }

    private static IEnumerable<DailyTip> CategoriesAboveNormal(SpendingHistory month, int throughDay)
    {
        return CategoriesOf(month, throughDay)
            .Select(category =>
            {
                bool InCategory(Spending.Spending x) => IsVariable(x) && x.CategoryId == category.Id;
                var current = month.Current(throughDay, InCategory);
                var normal = month.Normal(throughDay, InCategory);
                return (category.Name, Current: current, Excess: current - normal, Normal: normal);
            })
            .Where(x => Threshold.Exceeds(x.Excess, x.Normal))
            .OrderByDescending(x => x.Excess)
            .ThenBy(x => x.Name, StringComparer.CurrentCulture)
            .Take(MaxCategoryTips)
            .Select(x => new DailyTip(DailyTipRule.CategoryAboveNormal, NotificationSeverity.Info,
            [
                NotificationTextPart.Of($"Reduza os gastos com {x.Name}: você já gastou "),
                NotificationTextPart.Of(new Money(x.Current)),
                NotificationTextPart.Of(" este mês, "),
                NotificationTextPart.Of(new Money(x.Excess)),
                NotificationTextPart.Of($" acima do normal até o dia {throughDay}."),
            ]));
    }

    private static List<(Guid Id, string Name)> CategoriesOf(SpendingHistory month, int throughDay)
    {
        var first = month.Month.FirstDay;
        var last = first.AddDays(throughDay - 1);
        return month.Spending
            .Where(x => IsVariable(x) && x.Date >= first && x.Date <= last)
            .Select(x => (Id: x.CategoryId, Name: x.CategoryName))
            .Distinct()
            .ToList();
    }

    private static DailyTip? MonthPace(SpendingHistory month, DateOnly today, int throughDay)
    {
        var current = month.Current(throughDay, IsVariable);
        var normal = month.Normal(throughDay, IsVariable);
        var excess = current - normal;
        if (!Threshold.Exceeds(excess, normal))
        {
            return null;
        }

        var severity = Threshold.Exceeds(excess, normal, Threshold.StrongPercent, Threshold.StrongAmount)
            ? NotificationSeverity.Warning
            : NotificationSeverity.Info;
        var remainingDays = month.Month.LastDay.Day - today.Day + 1;
        var allowance = new Money((month.NormalWholeMonth(IsVariable) - current) / remainingDays);
        IReadOnlyList<NotificationTextPart> parts = allowance.Amount > 0
            ?
            [
                NotificationTextPart.Of("No ritmo atual, o mês fecha acima do normal. Para voltar ao normal, gaste até "),
                NotificationTextPart.Of(allowance),
                NotificationTextPart.Of(" por dia no variável."),
            ]
            : [NotificationTextPart.Of("Evite gastos variáveis nos próximos dias: o normal do mês já foi atingido.")];
        return new DailyTip(DailyTipRule.MonthPace, severity, parts);
    }

    /// <summary>
    /// Regra 3: ocorrências fixas efetivadas ontem (fora do cartão pela baixa; no cartão, pela data da compra), contra a mediana
    /// mensal da mesma descrição nos 6 meses anteriores ao mês da ocorrência. Precisa da descrição em pelo menos 3 desses meses.
    /// </summary>
    private static IEnumerable<DailyTip> FixedBillsAboveNormal(DateOnly yesterday, IReadOnlyList<Spending.Spending> spending)
    {
        var history = SpendingHistory.Of(ReferenceMonth.FromDate(yesterday), spending);
        if (!history.IsEnough)
        {
            yield break;
        }

        var paidYesterday = spending
            .Where(x => x.IsFixed && (x.IsCard ? x.Date == yesterday : x.EffectiveDate == yesterday))
            .OrderBy(x => x.MerchantName, StringComparer.CurrentCulture);
        foreach (var bill in paidYesterday)
        {
            var months = history.HistoryMonths
                .Select(month => spending.Where(x => x.MerchantId == bill.MerchantId && ReferenceMonth.FromDate(x.Date) == month).Sum(x => x.Amount))
                .Where(total => total > 0)
                .ToList();
            if (months.Count < SpendingHistory.MinimumMonths)
            {
                continue;
            }

            var normal = SpendingHistory.Median(months);
            var excess = bill.Amount - normal;
            if (Threshold.Exceeds(excess, normal))
            {
                yield return new DailyTip(DailyTipRule.FixedBillAboveNormal, NotificationSeverity.Info,
                [
                    NotificationTextPart.Of($"A conta {bill.MerchantName} deste mês veio "),
                    NotificationTextPart.Of(new Money(bill.Amount)),
                    NotificationTextPart.Of(", "),
                    NotificationTextPart.Of(new Money(excess)),
                    NotificationTextPart.Of(" acima do normal. Vale revisar o consumo."),
                ]);
            }
        }
    }

    private static bool IsVariable(Spending.Spending spending) => !spending.IsFixed;
}
