using System.Globalization;
using Ags.Finance.Modules.Notifications.Application.GenerateNotifications.Spending;
using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Notifications.Application.GenerateNotifications.MonthClosing;

/// <summary>
/// As duas regras do fechamento do mês (#168), puras, sobre um mês já completo. Só reconhecem o que deu certo: mês no negativo
/// ou gasto acima do normal não geram frase.
/// </summary>
internal static class MonthClosingRules
{
    private static readonly CultureInfo s_culture = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Regra 1: receitas recebidas menos despesas do mês de referência, quando positivo.</summary>
    public static NotificationMessage? Positive(ReferenceMonth month, Money receivedIncome, Money expenses)
    {
        var balance = receivedIncome - expenses;
        return balance.Amount <= 0
            ? null
            : Message(
                NotificationTextPart.Of($"Parabéns! {Capitalize(MonthName(month))} fechou no positivo: sobraram "),
                NotificationTextPart.Of(balance),
                NotificationTextPart.Of("."));
    }

    /// <summary>
    /// Regra 2: gasto variável do mês, pela data, abaixo da mediana dos 6 meses anteriores em mais de 15% e de R$ 150,00.
    /// Sem 3 meses de histórico não se aplica.
    /// </summary>
    public static NotificationMessage? BelowNormal(ReferenceMonth month, IReadOnlyList<Spending.Spending> spending)
    {
        var history = SpendingHistory.Of(month, spending);
        if (!history.IsEnough)
        {
            return null;
        }

        var current = history.Current(31, IsVariable);
        var normal = history.NormalWholeMonth(IsVariable);
        var saved = normal - current;
        return Threshold.Exceeds(saved, normal)
            ? Message(
                NotificationTextPart.Of("Você gastou "),
                NotificationTextPart.Of(new Money(saved)),
                NotificationTextPart.Of($" a menos que o normal no variável em {MonthName(month)}. Bom trabalho!"))
            : null;
    }

    public static string MonthName(ReferenceMonth month) => s_culture.DateTimeFormat.GetMonthName(month.Month);

    public static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpper(text[0], s_culture) + text[1..];

    private static NotificationMessage Message(params NotificationTextPart[] parts) => new(NotificationSeverity.Positive, parts);

    private static bool IsVariable(Spending.Spending spending) => !spending.IsFixed;
}
