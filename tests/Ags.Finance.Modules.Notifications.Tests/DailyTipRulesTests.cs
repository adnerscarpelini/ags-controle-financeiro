using Ags.Finance.Modules.Notifications.Application.GenerateNotifications.DailyTips;
using Ags.Finance.Modules.Notifications.Application.GenerateNotifications.Spending;
using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.SharedKernel;
using SpendingRow = Ags.Finance.Modules.Notifications.Application.GenerateNotifications.Spending.Spending;

namespace Ags.Finance.Modules.Notifications.Tests;

/// <summary>Regras das dicas do dia (#167), sem banco: mediana dos 6 meses, limites de 15% e R$ 150,00 e o dia 6.</summary>
public sealed class DailyTipRulesTests
{
    private static readonly Guid s_market = Guid.CreateVersion7();
    private static readonly Guid s_restaurant = Guid.CreateVersion7();
    private static readonly Guid s_leisure = Guid.CreateVersion7();
    private static readonly Guid s_home = Guid.CreateVersion7();
    private static readonly Guid s_power = Guid.CreateVersion7();

    private readonly List<SpendingRow> _spending = [];

    [Fact]
    public void CategoryAboveTheNormalPaceBecomesATip()
    {
        History(s_market, "Mercado", 860m, day: 5);
        Variable(new DateOnly(2026, 12, 5), s_market, "Mercado", 1240m);

        var tips = Evaluate(new DateOnly(2026, 12, 13));

        var tip = Assert.Single(tips, x => x.Rule == DailyTipRule.CategoryAboveNormal);
        Assert.Equal("Reduza os gastos com Mercado: você já gastou R$ 1.240,00 este mês, R$ 380,00 acima do normal até o dia 12.", Text(tip));
        Assert.Equal(NotificationSeverity.Info, tip.Severity);
    }

    [Fact]
    public void CategoryAboveByPercentButNotByAmountIsIgnored()
    {
        History(s_market, "Mercado", 500m, day: 5);
        Variable(new DateOnly(2026, 12, 5), s_market, "Mercado", 600m);

        Assert.Empty(Evaluate(new DateOnly(2026, 12, 13)));
    }

    [Fact]
    public void OnlyTheTwoCategoriesWithTheLargestExcessBecomeTips()
    {
        History(s_market, "Mercado", 1000m, day: 5);
        History(s_restaurant, "Restaurantes", 1000m, day: 5);
        History(s_leisure, "Lazer", 1000m, day: 5);
        Variable(new DateOnly(2026, 12, 5), s_market, "Mercado", 1500m);
        Variable(new DateOnly(2026, 12, 5), s_restaurant, "Restaurantes", 1400m);
        Variable(new DateOnly(2026, 12, 5), s_leisure, "Lazer", 1300m);

        var tips = Evaluate(new DateOnly(2026, 12, 13)).Where(x => x.Rule == DailyTipRule.CategoryAboveNormal).ToList();

        Assert.Equal(2, tips.Count);
        Assert.StartsWith("Reduza os gastos com Mercado", Text(tips[0]), StringComparison.Ordinal);
        Assert.StartsWith("Reduza os gastos com Restaurantes", Text(tips[1]), StringComparison.Ordinal);
    }

    [Fact]
    public void BeforeTheSixthDayThePaceRulesDoNotRun()
    {
        History(s_market, "Mercado", 300m, day: 1);
        Variable(new DateOnly(2026, 12, 2), s_market, "Mercado", 3000m);

        Assert.Empty(Evaluate(new DateOnly(2026, 12, 4)));
    }

    [Fact]
    public void MonthPaceSomewhatAboveIsInfoWithADailyAllowance()
    {
        // Normal até o dia 12: R$ 2.000,00; mês inteiro: R$ 6.000,00. Gasto: R$ 2.400,00 (20% e R$ 400,00 acima).
        History(s_market, "Mercado", 2000m, day: 5);
        History(s_home, "Casa", 4000m, day: 20);
        Variable(new DateOnly(2026, 12, 5), s_market, "Mercado", 2100m);
        Variable(new DateOnly(2026, 12, 6), s_home, "Casa", 300m);

        var tip = Assert.Single(Evaluate(new DateOnly(2026, 12, 13)), x => x.Rule == DailyTipRule.MonthPace);

        Assert.Equal(NotificationSeverity.Info, tip.Severity);
        // (6.000,00 − 2.400,00) ÷ 19 dias (13 a 31) = 189,47.
        Assert.Equal("No ritmo atual, o mês fecha acima do normal. Para voltar ao normal, gaste até R$ 189,47 por dia no variável.", Text(tip));
    }

    [Fact]
    public void MonthPaceFarAboveIsAWarning()
    {
        History(s_market, "Mercado", 2500m, day: 5);
        History(s_home, "Casa", 4000m, day: 20);
        Variable(new DateOnly(2026, 12, 5), s_market, "Mercado", 3400m);

        var tip = Assert.Single(Evaluate(new DateOnly(2026, 12, 13)), x => x.Rule == DailyTipRule.MonthPace);

        Assert.Equal(NotificationSeverity.Warning, tip.Severity);
    }

    [Fact]
    public void MonthAlreadyAboveTheWholeMonthNormalSaysToAvoidVariableSpending()
    {
        History(s_market, "Mercado", 1000m, day: 5);
        Variable(new DateOnly(2026, 12, 5), s_market, "Mercado", 1600m);

        var tip = Assert.Single(Evaluate(new DateOnly(2026, 12, 13)), x => x.Rule == DailyTipRule.MonthPace);

        Assert.Equal("Evite gastos variáveis nos próximos dias: o normal do mês já foi atingido.", Text(tip));
        Assert.DoesNotContain(tip.Parts, x => x.Amount is { Amount: < 0 });
    }

    [Fact]
    public void FixedBillPaidYesterdayAboveTheNormalBecomesATip()
    {
        Fixed(s_power, "CPFL Paulista", 360m, day: 10);
        Bill(new DateOnly(2026, 12, 12), 520m, effective: new DateOnly(2026, 12, 12));

        var tip = Assert.Single(Evaluate(new DateOnly(2026, 12, 13)));

        Assert.Equal(DailyTipRule.FixedBillAboveNormal, tip.Rule);
        Assert.Equal("A conta CPFL Paulista deste mês veio R$ 520,00, R$ 160,00 acima do normal. Vale revisar o consumo.", Text(tip));
    }

    [Fact]
    public void FixedBillPaidBeforeYesterdayIsNotRepeated()
    {
        Fixed(s_power, "CPFL Paulista", 360m, day: 10);
        Bill(new DateOnly(2026, 12, 12), 520m, effective: new DateOnly(2026, 12, 12));

        Assert.Empty(Evaluate(new DateOnly(2026, 12, 14)));
    }

    [Fact]
    public void PendingFixedBillIsNotAnalyzed()
    {
        Fixed(s_power, "CPFL Paulista", 360m, day: 10);
        Bill(new DateOnly(2026, 12, 12), 520m, effective: null);

        Assert.Empty(Evaluate(new DateOnly(2026, 12, 13)));
    }

    [Fact]
    public void FixedCardSubscriptionBoughtYesterdayIsAnalyzed()
    {
        Fixed(s_power, "Streaming", 60m, day: 10, card: true);
        _spending.Add(new SpendingRow(new DateOnly(2026, 12, 12), 260m, s_home, "Casa", s_power, "Streaming", true, true, null));

        var tip = Assert.Single(Evaluate(new DateOnly(2026, 12, 13)));

        Assert.Equal(DailyTipRule.FixedBillAboveNormal, tip.Rule);
    }

    [Fact]
    public void AnOutlierMonthDoesNotPullTheMedian()
    {
        History(s_market, "Mercado", 1000m, day: 5);
        Variable(new DateOnly(2026, 11, 6), s_market, "Mercado", 20000m);
        Variable(new DateOnly(2026, 12, 5), s_market, "Mercado", 1300m);

        var tips = Evaluate(new DateOnly(2026, 12, 13));

        Assert.Contains(tips, x => x.Rule == DailyTipRule.CategoryAboveNormal);
        Assert.Equal(1000m, SpendingHistory.Median([1000m, 1000m, 1000m, 1000m, 1000m, 21000m]));
    }

    [Fact]
    public void LessThanThreeMonthsOfHistoryCreatesNoTip()
    {
        Variable(new DateOnly(2026, 10, 5), s_market, "Mercado", 100m);
        Variable(new DateOnly(2026, 11, 5), s_market, "Mercado", 100m);
        Variable(new DateOnly(2026, 12, 5), s_market, "Mercado", 3000m);

        Assert.Empty(Evaluate(new DateOnly(2026, 12, 13)));
    }

    [Fact]
    public void SpendingWithinTheNormalCreatesNoTip()
    {
        History(s_market, "Mercado", 1000m, day: 5);
        Variable(new DateOnly(2026, 12, 5), s_market, "Mercado", 1050m);

        Assert.Empty(Evaluate(new DateOnly(2026, 12, 13)));
    }

    [Fact]
    public void OnTheFirstDayTheFixedBillUsesTheMonthsBeforeYesterday()
    {
        Fixed(s_power, "CPFL Paulista", 360m, day: 10, lastMonth: new ReferenceMonth(2026, 10));
        Bill(new DateOnly(2026, 11, 30), 520m, effective: new DateOnly(2026, 11, 30));

        Assert.Equal(new DateOnly(2026, 5, 1), DailyTipRules.FirstDayToRead(new DateOnly(2026, 12, 1)));
        Assert.Single(Evaluate(new DateOnly(2026, 12, 1)));
    }

    private IReadOnlyList<DailyTip> Evaluate(DateOnly today) => DailyTipRules.Evaluate(today, _spending);

    /// <summary>Um gasto variável igual em cada um dos 6 meses anteriores a dezembro de 2026.</summary>
    private void History(Guid category, string name, decimal amount, int day)
    {
        for (var month = new ReferenceMonth(2026, 6); month.CompareTo(new ReferenceMonth(2026, 11)) <= 0; month = month.AddMonths(1))
        {
            Variable(new DateOnly(month.Year, month.Month, day), category, name, amount);
        }
    }

    private void Fixed(Guid merchant, string name, decimal amount, int day, bool card = false, ReferenceMonth? lastMonth = null)
    {
        var last = lastMonth ?? new ReferenceMonth(2026, 11);
        for (var month = last.AddMonths(-5); month.CompareTo(last) <= 0; month = month.AddMonths(1))
        {
            var date = new DateOnly(month.Year, month.Month, day);
            _spending.Add(new SpendingRow(date, amount, s_home, "Casa", merchant, name, true, card, card ? null : date));
        }
    }

    private void Bill(DateOnly date, decimal amount, DateOnly? effective)
        => _spending.Add(new SpendingRow(date, amount, s_home, "Casa", s_power, "CPFL Paulista", true, false, effective));

    private void Variable(DateOnly date, Guid category, string name, decimal amount)
        => _spending.Add(new SpendingRow(date, amount, category, name, Guid.CreateVersion7(), "Loja", false, false, date));

    private static string Text(DailyTip tip)
        => string.Concat(tip.Parts.Select(x => x.Amount is { } amount ? amount.ToString() : x.Text));
}
