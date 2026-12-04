using Ags.Finance.Modules.Notifications.Contracts;

namespace Ags.Finance.Modules.Notifications.Tests;

/// <summary>Fechamento do mês (#168) pela rotina, com os lançamentos reais.</summary>
public sealed class MonthClosingTests : ModulesFixture
{
    [Fact]
    public async Task APositiveMonthCreatesAGreenNotificationOnTheFirstDay()
    {
        await IncomeAsync(new DateOnly(2026, 11, 5), 9000m);
        await ExpenseAsync(new DateOnly(2026, 11, 10), 7150m);
        Today(2026, 12, 1);

        await Routine.RunAsync();

        var notification = Assert.Single(await NotificationsAsync(NotificationKind.MonthClosing));
        Assert.Equal(NotificationSeverity.Positive, notification.Summary.Severity);
        Assert.Equal("Novembro fechou bem", notification.Summary.Title);
        Assert.Equal(["Parabéns! Novembro fechou no positivo: sobraram R$ 1.850,00."], notification.Content.Messages.Select(Text));
    }

    [Fact]
    public async Task ItIsCreatedOnceEvenWhenTheAppStartsLater()
    {
        await IncomeAsync(new DateOnly(2026, 11, 5), 9000m);
        await ExpenseAsync(new DateOnly(2026, 11, 10), 7150m);

        Today(2026, 12, 2);
        await Routine.RunAsync();
        Today(2026, 12, 3);
        await Routine.RunAsync();
        Today(2026, 12, 20);
        await Routine.RunAsync();

        var notification = Assert.Single(await NotificationsAsync(NotificationKind.MonthClosing));
        Assert.Equal(new DateOnly(2026, 12, 2), notification.Summary.ReferenceDate);
    }

    [Fact]
    public async Task PendingIncomeDoesNotCountAndANegativeMonthCreatesNothing()
    {
        await IncomeAsync(new DateOnly(2026, 11, 5), 9000m);
        await IncomeAsync(new DateOnly(2026, 11, 25), 5000m, received: false);
        await ExpenseAsync(new DateOnly(2026, 11, 10), 10000m);
        Today(2026, 12, 1);

        await Routine.RunAsync();

        Assert.Empty(await NotificationsAsync(NotificationKind.MonthClosing));
    }

    [Fact]
    public async Task OnNewYearsDayItIsAboutDecemberOfTheYearBefore()
    {
        await IncomeAsync(new DateOnly(2026, 12, 5), 3000m);
        await ExpenseAsync(new DateOnly(2026, 12, 10), 1000m);
        Today(2027, 1, 1);

        await Routine.RunAsync();

        var notification = Assert.Single(await NotificationsAsync(NotificationKind.MonthClosing));
        Assert.Equal(["Parabéns! Dezembro fechou no positivo: sobraram R$ 2.000,00."], notification.Content.Messages.Select(Text));
    }

    [Fact]
    public async Task BothRulesComeInASingleNotification()
    {
        for (var month = 5; month <= 10; month++)
        {
            await ExpenseAsync(new DateOnly(2026, month, 10), 6000m);
        }

        await IncomeAsync(new DateOnly(2026, 11, 5), 9000m);
        await ExpenseAsync(new DateOnly(2026, 11, 10), 4800m);
        Today(2026, 12, 1);

        await Routine.RunAsync();

        var notification = Assert.Single(await NotificationsAsync(NotificationKind.MonthClosing));
        Assert.Equal(
            [
                "Parabéns! Novembro fechou no positivo: sobraram R$ 4.200,00.",
                "Você gastou R$ 1.200,00 a menos que o normal no variável em novembro. Bom trabalho!",
            ],
            notification.Content.Messages.Select(Text));
    }

    private static string Text(NotificationMessage message)
        => string.Concat(message.Parts.Select(x => x.Amount is { } amount ? amount.ToString() : x.Text));
}
