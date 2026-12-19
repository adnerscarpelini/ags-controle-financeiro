using Ags.Finance.SharedKernel;

namespace Ags.Finance.Web.Components.Common;

/// <summary>
/// Ênfase semântica dos valores. O sinal e o rótulo identificam a movimentação;
/// a cor destaca recebimentos, previsões e situações que exigem atenção.
/// </summary>
internal static class ValueColor
{
    public const string Neutral = "value-neutral";
    public const string Positive = "value-positive";
    public const string Negative = "value-negative";
    public const string Forecast = "value-forecast";

    public static string Expense(Money value) => Neutral;

    public static string Income(Money value) => value.IsZero ? Neutral : Positive;

    public static string Balance(Money value) => value.IsNegative ? Negative : Neutral;

    /// <summary>Obrigações regulares têm valor neutro, e créditos recebem a ênfase positiva.</summary>
    public static string Owed(Money value) => value.IsNegative ? Positive : Neutral;

    public static string Expected(Money value) => value.IsZero ? Neutral : Forecast;

    public static string Overdue(Money value) => value.IsZero ? Neutral : Negative;

    public static string Percent(decimal? percent) => percent switch
    {
        > 0 => Positive,
        < 0 => Negative,
        _ => Neutral,
    };
}
