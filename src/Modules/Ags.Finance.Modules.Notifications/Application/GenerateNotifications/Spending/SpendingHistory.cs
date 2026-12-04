using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Notifications.Application.GenerateNotifications.Spending;

/// <summary>
/// O "normal" das dicas e do fechamento do mês: a mediana dos 6 meses completos anteriores a um mês. A mediana ignora um mês
/// fora da curva. Só valem como histórico os meses com alguma despesa, e são precisos pelo menos 3.
/// </summary>
internal sealed class SpendingHistory
{
    public const int Months = 6;
    public const int MinimumMonths = 3;

    private readonly IReadOnlyList<Spending> _spending;

    private SpendingHistory(ReferenceMonth month, IReadOnlyList<ReferenceMonth> history, IReadOnlyList<Spending> spending)
    {
        Month = month;
        HistoryMonths = history;
        _spending = spending;
    }

    /// <summary>Mês analisado.</summary>
    public ReferenceMonth Month { get; }

    /// <summary>Meses do histórico que tiveram alguma despesa, do mais antigo para o mais recente.</summary>
    public IReadOnlyList<ReferenceMonth> HistoryMonths { get; }

    public bool IsEnough => HistoryMonths.Count >= MinimumMonths;

    /// <summary>Todas as despesas lidas.</summary>
    public IReadOnlyList<Spending> Spending => _spending;

    /// <summary>Primeiro dia que precisa ser lido para analisar <paramref name="month"/>.</summary>
    public static DateOnly FirstDayToRead(ReferenceMonth month) => month.AddMonths(-Months).FirstDay;

    public static SpendingHistory Of(ReferenceMonth month, IReadOnlyList<Spending> spending)
    {
        var months = Enumerable.Range(1, Months).Select(offset => month.AddMonths(-offset)).Reverse()
            .Where(candidate => spending.Any(x => ReferenceMonth.FromDate(x.Date) == candidate))
            .ToList();
        return new SpendingHistory(month, months, spending);
    }

    /// <summary>Despesas do mês analisado até o dia informado (inclusive) que atendem ao filtro.</summary>
    public decimal Current(int throughDay, Func<Spending, bool> filter)
        => Sum(Month, throughDay, filter);

    /// <summary>Mediana, entre os meses do histórico, do gasto do dia 1 ao <paramref name="throughDay"/> (limitado ao fim de cada mês).</summary>
    public decimal Normal(int throughDay, Func<Spending, bool> filter)
        => Median(HistoryMonths.Select(month => Sum(month, throughDay, filter)));

    /// <summary>Mediana do mês inteiro entre os meses do histórico.</summary>
    public decimal NormalWholeMonth(Func<Spending, bool> filter) => Normal(31, filter);

    public static decimal Median(IEnumerable<decimal> values)
    {
        var ordered = values.Order().ToList();
        if (ordered.Count == 0)
        {
            return 0m;
        }

        var middle = ordered.Count / 2;
        return ordered.Count % 2 == 1 ? ordered[middle] : (ordered[middle - 1] + ordered[middle]) / 2m;
    }

    private decimal Sum(ReferenceMonth month, int throughDay, Func<Spending, bool> filter)
    {
        var last = month.FirstDay.AddDays(Math.Min(throughDay, month.LastDay.Day) - 1);
        return _spending.Where(x => x.Date >= month.FirstDay && x.Date <= last && filter(x)).Sum(x => x.Amount);
    }
}

/// <summary>Quando uma diferença vale um aviso: passa dos dois limites ao mesmo tempo.</summary>
internal static class Threshold
{
    public const decimal Percent = 0.15m;
    public const decimal Amount = 150m;
    public const decimal StrongPercent = 0.30m;
    public const decimal StrongAmount = 300m;

    public static bool Exceeds(decimal difference, decimal normal, decimal percent = Percent, decimal amount = Amount)
        => difference > amount && (normal <= 0 || difference / normal > percent);

    /// <summary>Percentual inteiro da diferença sobre o normal, para o texto.</summary>
    public static int PercentOf(decimal difference, decimal normal)
        => normal <= 0 ? 100 : (int)Math.Round(difference / normal * 100m, MidpointRounding.AwayFromZero);
}
