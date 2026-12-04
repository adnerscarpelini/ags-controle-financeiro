using Ags.Finance.Modules.Notifications.Application.GenerateNotifications.MonthClosing;
using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.SharedKernel;
using SpendingRow = Ags.Finance.Modules.Notifications.Application.GenerateNotifications.Spending.Spending;

namespace Ags.Finance.Modules.Notifications.Tests;

/// <summary>Regras do fechamento do mês (#168), sem banco.</summary>
public sealed class MonthClosingRulesTests
{
    private static readonly ReferenceMonth s_november = new(2026, 11);

    [Fact]
    public void APositiveMonthSaysHowMuchWasLeft()
    {
        var message = MonthClosingRules.Positive(s_november, new Money(9000m), new Money(7150m));

        Assert.NotNull(message);
        Assert.Equal(NotificationSeverity.Positive, message.Severity);
        Assert.Equal("Parabéns! Novembro fechou no positivo: sobraram R$ 1.850,00.", Text(message));
    }

    [Theory]
    [InlineData(7000, 7150)]
    [InlineData(7150, 7150)]
    public void ANegativeOrZeroMonthHasNoMessage(decimal income, decimal expenses)
        => Assert.Null(MonthClosingRules.Positive(s_november, new Money(income), new Money(expenses)));

    [Fact]
    public void VariableSpendingWellBelowTheNormalIsRecognized()
    {
        // Mediana R$ 6.000,00; novembro R$ 4.800,00: 20% e R$ 1.200,00 abaixo.
        var spending = History(6000m).Append(Variable(new DateOnly(2026, 11, 10), 4800m)).ToList();

        var message = MonthClosingRules.BelowNormal(s_november, spending);

        Assert.NotNull(message);
        Assert.Equal("Você gastou R$ 1.200,00 a menos que o normal no variável em novembro. Bom trabalho!", Text(message));
    }

    [Fact]
    public void VariableSpendingWithinTheNormalHasNoMessage()
    {
        var spending = History(6000m).Append(Variable(new DateOnly(2026, 11, 10), 5900m)).ToList();

        Assert.Null(MonthClosingRules.BelowNormal(s_november, spending));
    }

    [Fact]
    public void FixedSpendingDoesNotCountAsVariable()
    {
        var spending = History(6000m)
            .Append(Variable(new DateOnly(2026, 11, 10), 4800m))
            .Append(new SpendingRow(new DateOnly(2026, 11, 12), 3000m, Guid.Empty, "Casa", Guid.Empty, "Financiamento", true, false, null))
            .ToList();

        Assert.NotNull(MonthClosingRules.BelowNormal(s_november, spending));
    }

    [Fact]
    public void WithoutThreeMonthsOfHistoryTheSecondRuleDoesNotApply()
    {
        var spending = new List<SpendingRow>
        {
            Variable(new DateOnly(2026, 9, 10), 6000m),
            Variable(new DateOnly(2026, 10, 10), 6000m),
            Variable(new DateOnly(2026, 11, 10), 1000m),
        };

        Assert.Null(MonthClosingRules.BelowNormal(s_november, spending));
    }

    private static IEnumerable<SpendingRow> History(decimal amount)
        => Enumerable.Range(5, 6).Select(month => Variable(new DateOnly(2026, month, 10), amount));

    private static SpendingRow Variable(DateOnly date, decimal amount)
        => new(date, amount, Guid.Empty, "Mercado", Guid.CreateVersion7(), "Loja", false, false, date);

    private static string Text(NotificationMessage message)
        => string.Concat(message.Parts.Select(x => x.Amount is { } amount ? amount.ToString() : x.Text));
}
