using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Notifications.Tests;

/// <summary>Dicas do dia (#167) pela rotina, com os lançamentos reais de Transactions.</summary>
public sealed class DailyTipsTests : ModulesFixture
{
    [Fact]
    public async Task VariableSpendingAboveTheNormalCreatesOneDailyTipsNotification()
    {
        var market = await SubcategoryAsync("Mercado", "Compras");
        var store = await MerchantAsync("Mercado Exemplo", market);
        for (var month = 6; month <= 11; month++)
        {
            await ExpenseAsync(new DateOnly(2026, month, 5), 860m, merchant: store, subcategory: market);
        }

        await ExpenseAsync(new DateOnly(2026, 12, 5), 1240m, merchant: store, subcategory: market);
        Today(2026, 12, 13);

        await Routine.RunAsync();
        await Routine.RunAsync();

        var notification = Assert.Single(await NotificationsAsync(NotificationKind.DailyTips));
        Assert.Equal("2 dicas para economizar", notification.Summary.Title);
        Assert.Equal(NotificationSeverity.Warning, notification.Summary.Severity);
        Assert.Equal(
            [
                "Reduza os gastos com Mercado: você já gastou R$ 1.240,00 este mês, R$ 380,00 acima do normal até o dia 12.",
                "Evite gastos variáveis nos próximos dias: o normal do mês já foi atingido.",
            ],
            notification.Content.Messages.Select(Text));
        Assert.Contains(notification.Content.Messages[0].Parts, x => x.Amount == new Money(380m));
    }

    [Fact]
    public async Task AnInstallmentPurchaseCountsWholeOnThePurchaseDay()
    {
        var market = await SubcategoryAsync("Eletrônicos", "Loja");
        var store = await MerchantAsync("Loja Exemplo", market);
        for (var month = 6; month <= 11; month++)
        {
            await ExpenseAsync(new DateOnly(2026, month, 5), 200m, merchant: store, subcategory: market);
        }

        var card = await CardAsync("Cartão Exemplo");
        await PurchaseAsync(card, new DateOnly(2026, 12, 12), 3000m, installments: 10, merchant: store, subcategory: market);
        Today(2026, 12, 13);

        await Routine.RunAsync();

        var notification = Assert.Single(await NotificationsAsync(NotificationKind.DailyTips));
        Assert.StartsWith("Reduza os gastos com Eletrônicos: você já gastou R$ 3.000,00 este mês", Text(notification.Content.Messages[0]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFixedBillPaidYesterdayAboveTheNormalIsATipAndAPendingOneIsNot()
    {
        var power = await MerchantAsync("Energia Exemplo");
        var water = await MerchantAsync("Água Exemplo");
        Assert.True((await Entries.CreateRecurringAsync(new(new(new DateOnly(2026, 12, 20), power, ExpenseSubcategoryId, AccountId, new Money(360m), IsPaid: false)))).Succeeded);
        Assert.True((await Entries.CreateRecurringAsync(new(new(new DateOnly(2026, 12, 20), water, ExpenseSubcategoryId, AccountId, new Money(90m), IsPaid: false)))).Succeeded);
        for (var month = 6; month <= 11; month++)
        {
            await ExpenseAsync(new DateOnly(2026, month, 10), 360m, merchant: power);
            await ExpenseAsync(new DateOnly(2026, month, 10), 90m, merchant: water);
        }

        await ExpenseAsync(new DateOnly(2026, 12, 3), 520m, merchant: power);
        await ExpenseAsync(new DateOnly(2026, 12, 3), 400m, paid: false, merchant: water);
        Today(2026, 12, 4);

        await Routine.RunAsync();

        var notification = Assert.Single(await NotificationsAsync(NotificationKind.DailyTips));
        Assert.Equal(NotificationSeverity.Info, notification.Summary.Severity);
        Assert.Equal(["A conta Energia Exemplo deste mês veio R$ 520,00, R$ 160,00 acima do normal. Vale revisar o consumo."], notification.Content.Messages.Select(Text));
    }

    [Fact]
    public async Task NoTipCreatesNoNotification()
    {
        for (var month = 6; month <= 12; month++)
        {
            await ExpenseAsync(new DateOnly(2026, month, 5), 300m);
        }

        Today(2026, 12, 13);

        await Routine.RunAsync();

        Assert.Empty(await NotificationsAsync(NotificationKind.DailyTips));
    }

    private static string Text(NotificationMessage message)
        => string.Concat(message.Parts.Select(x => x.Amount is { } amount ? amount.ToString() : x.Text));
}
