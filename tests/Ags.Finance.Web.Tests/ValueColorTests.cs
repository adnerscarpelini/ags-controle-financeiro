using Ags.Finance.SharedKernel;
using Ags.Finance.Web.Components.Common;

namespace Ags.Finance.Web.Tests;

/// <summary>Valores rotineiros são neutros e o feedback financeiro usa ênfase semântica.</summary>
public sealed class ValueColorTests
{
    [Theory]
    [InlineData(10, ValueColor.Neutral)]
    [InlineData(-10, ValueColor.Neutral)]
    [InlineData(0, ValueColor.Neutral)]
    public void AnExpenseIsNeutral(decimal amount, string expected)
        => Assert.Equal(expected, ValueColor.Expense(new Money(amount)));

    [Theory]
    [InlineData(10, ValueColor.Positive)]
    [InlineData(0, ValueColor.Neutral)]
    public void AnIncomeIsGreenUnlessItIsZero(decimal amount, string expected)
        => Assert.Equal(expected, ValueColor.Income(new Money(amount)));

    [Theory]
    [InlineData(10, ValueColor.Neutral)]
    [InlineData(-10, ValueColor.Negative)]
    [InlineData(0, ValueColor.Neutral)]
    public void OnlyANegativeBalanceSignalsAttention(decimal amount, string expected)
        => Assert.Equal(expected, ValueColor.Balance(new Money(amount)));

    [Theory]
    [InlineData(10, ValueColor.Neutral)]
    [InlineData(-10, ValueColor.Positive)]
    [InlineData(0, ValueColor.Neutral)]
    public void AnAmountOwedIsNeutralAndACreditIsPositive(decimal amount, string expected)
        => Assert.Equal(expected, ValueColor.Owed(new Money(amount)));

    [Theory]
    [InlineData(10, ValueColor.Forecast, ValueColor.Negative)]
    [InlineData(0, ValueColor.Neutral, ValueColor.Neutral)]
    public void ForecastsAndOverdueAmountsHaveDistinctEmphasis(decimal amount, string forecast, string overdue)
    {
        Assert.Equal(forecast, ValueColor.Expected(new Money(amount)));
        Assert.Equal(overdue, ValueColor.Overdue(new Money(amount)));
    }

    [Fact]
    public void AnUnknownPercentIsNeutral()
        => Assert.Equal(ValueColor.Neutral, ValueColor.Percent(null));
}
