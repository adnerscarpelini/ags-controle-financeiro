using Ags.Finance.Modules.Invoices.Contracts;
using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Ags.Finance.Modules.Notifications.Tests;

/// <summary>Notificação de vencimentos (#166): vencidas, hoje e amanhã, com pendências fora do cartão e faturas.</summary>
public sealed class DueItemsTests : ModulesFixture
{
    [Fact]
    public async Task AnExpenseFromYesterdayIsOverdueAndCritical()
    {
        Today(2026, 12, 3);
        await ExpenseAsync(new DateOnly(2026, 12, 2), 120m, paid: false);

        await Routine.RunAsync();

        var notification = await SingleAsync();
        Assert.Equal(NotificationSeverity.Critical, notification.Summary.Severity);
        Assert.Equal("1 vencida", notification.Summary.Title);
        var group = Assert.Single(notification.Content.Groups);
        Assert.Equal(("Vencidas", NotificationSeverity.Critical, new Money(120m)), (group.Title, group.Severity, group.Total));
        var item = Assert.Single(group.Items);
        Assert.Equal(("Companhia de Luz", new DateOnly(2026, 12, 2), new Money(120m), "Conta Exemplo"), (item.Description, item.Date, item.Amount, item.Detail));
        Assert.Equal(new NotificationLink("/pendentes", "Ver pendências"), notification.Content.Link);
        Assert.Equal(Clock.Now, notification.Content.GeneratedAt);
    }

    [Fact]
    public async Task TodayAndTomorrowWithoutOverdueAreAWarning()
    {
        Today(2026, 12, 3);
        await ExpenseAsync(new DateOnly(2026, 12, 3), 50m, paid: false);
        await ExpenseAsync(new DateOnly(2026, 12, 4), 70m, paid: false);

        await Routine.RunAsync();

        var notification = await SingleAsync();
        Assert.Equal(NotificationSeverity.Warning, notification.Summary.Severity);
        Assert.Equal(["Vencem hoje", "Vencem amanhã"], notification.Content.Groups.Select(x => x.Title));
        Assert.Equal([NotificationSeverity.Warning, NotificationSeverity.Info], notification.Content.Groups.Select(x => x.Severity));
        Assert.Equal("2 vencendo hoje ou amanhã", notification.Summary.Title);
    }

    [Fact]
    public async Task OnlyTomorrowIsInfo()
    {
        Today(2026, 12, 3);
        await ExpenseAsync(new DateOnly(2026, 12, 4), 70m, paid: false);

        await Routine.RunAsync();

        var notification = await SingleAsync();
        Assert.Equal(NotificationSeverity.Info, notification.Summary.Severity);
        Assert.Equal("1 vencendo amanhã", notification.Summary.Title);
    }

    [Fact]
    public async Task OverdueAndSoonAreSummarizedInTheTitle()
    {
        Today(2026, 12, 3);
        await ExpenseAsync(new DateOnly(2026, 12, 1), 10m, paid: false);
        await ExpenseAsync(new DateOnly(2026, 11, 20), 10m, paid: false);
        await ExpenseAsync(new DateOnly(2026, 12, 3), 10m, paid: false);
        await ExpenseAsync(new DateOnly(2026, 12, 4), 10m, paid: false);
        await ExpenseAsync(new DateOnly(2026, 12, 4), 15m, paid: false);

        await Routine.RunAsync();

        var notification = await SingleAsync();
        Assert.Equal("2 vencidas e 3 vencendo hoje ou amanhã", notification.Summary.Title);
        Assert.Equal(new Money(25m), notification.Content.Groups.Single(x => x.Title == "Vencem amanhã").Total);
        Assert.Equal([new DateOnly(2026, 11, 20), new DateOnly(2026, 12, 1)], notification.Content.Groups[0].Items.Select(x => x.Date));
    }

    [Fact]
    public async Task AClosedInvoiceWithBalanceDueTodayIsListedWithTheCardAndTheBalance()
    {
        var card = await CardAsync("Cartão Exemplo", closingDay: 3, dueDay: 10);
        Today(2026, 11, 20);
        await PurchaseAsync(card, new DateOnly(2026, 11, 20), 1200m);
        Today(2026, 12, 10);
        await Provider.GetRequiredService<IInvoiceLifecycle>().CloseDueAsync();
        var invoice = Assert.Single(await Provider.GetRequiredService<IInvoiceCatalog>().GetMonthAsync(new ReferenceMonth(2026, 12)), x => x.CardExternalId == card);
        Assert.Equal(InvoiceStatus.Closed, invoice.Status);

        await Routine.RunAsync();

        var notification = await SingleAsync();
        var group = Assert.Single(notification.Content.Groups);
        Assert.Equal("Vencem hoje", group.Title);
        var item = Assert.Single(group.Items);
        Assert.Equal(("Fatura Cartão Exemplo", new DateOnly(2026, 12, 10), new Money(1200m)), (item.Description, item.Date, item.Amount));
    }

    [Fact]
    public async Task AnUnpaidClosedInvoicePastItsDueDateIsOverdue()
    {
        var card = await CardAsync("Cartão Exemplo", closingDay: 3, dueDay: 10);
        Today(2026, 11, 20);
        await PurchaseAsync(card, new DateOnly(2026, 11, 20), 300m);
        Today(2026, 12, 12);
        await Provider.GetRequiredService<IInvoiceLifecycle>().CloseDueAsync();

        await Routine.RunAsync();

        var notification = await SingleAsync();
        Assert.Equal(NotificationSeverity.Critical, notification.Summary.Severity);
        Assert.Equal("Fatura Cartão Exemplo", Assert.Single(notification.Content.Groups.Single(x => x.Title == "Vencidas").Items).Description);
    }

    [Fact]
    public async Task APaidInvoiceAndAPaidExpenseAreLeftOut()
    {
        var card = await CardAsync("Cartão Exemplo", closingDay: 3, dueDay: 10);
        Today(2026, 11, 20);
        await PurchaseAsync(card, new DateOnly(2026, 11, 20), 300m);
        Today(2026, 12, 10);
        await Provider.GetRequiredService<IInvoiceLifecycle>().CloseDueAsync();
        var paid = await Provider.GetRequiredService<IInvoicePaymentCatalog>().ConfirmPaymentAsync(
            new(Guid.CreateVersion7(), card, new ReferenceMonth(2026, 12), AccountId, new DateOnly(2026, 12, 9), new Money(300m), ConfirmSettlement: true));
        Assert.True(paid.Succeeded, paid.Error);
        await ExpenseAsync(new DateOnly(2026, 12, 10), 80m, paid: true);

        var result = await Routine.RunAsync();

        Assert.Empty(result.Created);
        Assert.Empty(await NotificationsAsync(NotificationKind.DueItems));
    }

    [Fact]
    public async Task AnExpenseAfterTomorrowAndAnIncomeAreLeftOut()
    {
        Today(2026, 12, 3);
        await ExpenseAsync(new DateOnly(2026, 12, 5), 70m, paid: false);
        await IncomeAsync(new DateOnly(2026, 12, 3), 5000m, received: false);

        await Routine.RunAsync();

        Assert.Empty(await NotificationsAsync(NotificationKind.DueItems));
    }

    [Fact]
    public async Task APendingTransferForTomorrowShowsOriginAndDestination()
    {
        Today(2026, 12, 3);
        var transfers = Provider.GetRequiredService<IRecurringTransferCatalog>();
        var created = await transfers.CreateAsync(new(AccountId, OtherAccountId, new DateOnly(2026, 12, 4), new Money(500m), IsConfirmed: false));
        Assert.True(created.Succeeded, created.Error);

        await Routine.RunAsync();

        var item = Assert.Single(Assert.Single((await SingleAsync()).Content.Groups, x => x.Title == "Vencem amanhã").Items);
        Assert.Equal(("Transferência para Reserva", "Sai de Conta Exemplo", new Money(500m)), (item.Description, item.Detail, item.Amount));
    }

    [Fact]
    public async Task NothingDueCreatesNoNotification()
    {
        Today(2026, 12, 3);

        var result = await Routine.RunAsync();

        Assert.Empty(result.Created);
        Assert.Empty((await Inbox.GetInboxAsync()).Items);
    }

    [Fact]
    public async Task RunningAgainTheSameDayDoesNotCreateAnother()
    {
        Today(2026, 12, 3);
        await ExpenseAsync(new DateOnly(2026, 12, 3), 50m, paid: false);
        await Routine.RunAsync();
        await ExpenseAsync(new DateOnly(2026, 12, 2), 90m, paid: false);

        var second = await Routine.RunAsync();

        Assert.Empty(second.Created);
        var notification = await SingleAsync();
        Assert.Equal("1 vencendo hoje", notification.Summary.Title);
    }

    [Fact]
    public async Task AtTheTurnOfTheYearTheFirstOfJanuaryIsTomorrow()
    {
        Today(2026, 12, 31);
        await ExpenseAsync(new DateOnly(2027, 1, 1), 40m, paid: false);

        await Routine.RunAsync();

        var notification = await SingleAsync();
        Assert.Equal(new DateOnly(2026, 12, 31), notification.Summary.ReferenceDate);
        Assert.Equal("Vencem amanhã", Assert.Single(notification.Content.Groups).Title);
    }

    private async Task<NotificationDetails> SingleAsync() => Assert.Single(await NotificationsAsync(NotificationKind.DueItems));
}
