using Ags.Finance.Modules.Accounts;
using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Invoices;
using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.Modules.Preferences;
using Ags.Finance.Modules.Reports;
using Ags.Finance.Modules.Transactions;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;
using Ags.Finance.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace Ags.Finance.Modules.Notifications.Tests;

/// <summary>
/// PostgreSQL isolado com os módulos reais que os geradores consultam (Accounts, Transactions, Invoices, Preferences e
/// Reports) e o de notificações, com um relógio no fuso de São Paulo que o teste move.
/// </summary>
public abstract class ModulesFixture : IAsyncLifetime
{
    private PostgresTestDatabase? _database;
    private ServiceProvider? _provider;

    internal TestClock Clock { get; } = TestClock.At(new DateOnly(2026, 12, 3));

    protected PostgresTestDatabase Database => _database ?? throw new InvalidOperationException("Fixture not initialized.");

    protected ServiceProvider Provider => _provider ?? throw new InvalidOperationException("Fixture not initialized.");

    protected Guid AccountId { get; private set; }

    protected Guid OtherAccountId { get; private set; }

    protected Guid MerchantId { get; private set; }

    protected Guid ExpenseSubcategoryId { get; private set; }

    protected Guid IncomeSubcategoryId { get; private set; }

    protected IEntryCatalog Entries => Provider.GetRequiredService<IEntryCatalog>();

    protected INotificationRoutine Routine => Provider.CreateScope().ServiceProvider.GetRequiredService<INotificationRoutine>();

    protected INotifications Inbox => Provider.CreateScope().ServiceProvider.GetRequiredService<INotifications>();

    public virtual async Task InitializeAsync()
    {
        _database = await PostgresTestDatabase.CreateAsync();
        _provider = ConfigureServices(new ServiceCollection()).BuildServiceProvider();
        await Provider.MigrateAccountsModuleAsync();
        await Provider.MigrateTransactionsModuleAsync();
        await Provider.MigrateInvoicesModuleAsync();
        await Provider.MigratePreferencesModuleAsync();
        await Provider.MigrateNotificationsModuleAsync();

        var accounts = Provider.GetRequiredService<IAccountCatalog>();
        var bank = await accounts.CreateBankAsync("Banco Exemplo");
        AccountId = (await accounts.SaveAccountAsync(new(null, bank.ExternalId!.Value, "Conta Exemplo", AccountKind.Checking, "green", new Money(1000), new DateOnly(2026, 1, 1)))).ExternalId!.Value;
        OtherAccountId = (await accounts.SaveAccountAsync(new(null, bank.ExternalId!.Value, "Reserva", AccountKind.Savings, "blue", new Money(0), new DateOnly(2026, 1, 1)))).ExternalId!.Value;
        var classifications = Provider.GetRequiredService<IClassificationCatalog>();
        var expenseCategory = await classifications.SaveCategoryAsync(null, "Casa", CategoryKind.Expense);
        ExpenseSubcategoryId = (await classifications.SaveSubcategoryAsync(null, expenseCategory.ExternalId!.Value, "Energia")).ExternalId!.Value;
        var incomeCategory = await classifications.SaveCategoryAsync(null, "Trabalho", CategoryKind.Income);
        IncomeSubcategoryId = (await classifications.SaveSubcategoryAsync(null, incomeCategory.ExternalId!.Value, "Salário")).ExternalId!.Value;
        MerchantId = await MerchantAsync("Companhia de Luz");
    }

    public async Task DisposeAsync()
    {
        if (_provider is not null)
        {
            await _provider.DisposeAsync();
        }

        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    protected virtual IServiceCollection ConfigureServices(IServiceCollection services) => services
        .AddLogging()
        .AddSingleton<TimeProvider>(Clock)
        .AddAccountsModule(Database.ConnectionString)
        .AddTransactionsModule(Database.ConnectionString)
        .AddInvoicesModule(Database.ConnectionString)
        .AddPreferencesModule(Database.ConnectionString)
        .AddReportsModule()
        .AddNotificationsModule(Database.ConnectionString);

    /// <summary>Move o relógio para o meio-dia do dia informado.</summary>
    protected void Today(int year, int month, int day) => Clock.Now = TestClock.At(new DateOnly(year, month, day)).Now;

    protected async Task<Guid> MerchantAsync(string name, Guid? subcategory = null)
    {
        var result = await Provider.GetRequiredService<IMerchantCatalog>().SaveAsync(null, name, subcategory ?? ExpenseSubcategoryId);
        Assert.True(result.Succeeded, result.Error);
        return result.ExternalId!.Value;
    }

    protected async Task<Guid> SubcategoryAsync(string category, string name)
    {
        var classifications = Provider.GetRequiredService<IClassificationCatalog>();
        var existing = (await classifications.GetCategoriesAsync()).FirstOrDefault(x => x.Name == category && x.Kind == CategoryKind.Expense);
        var categoryId = existing?.ExternalId ?? (await classifications.SaveCategoryAsync(null, category, CategoryKind.Expense)).ExternalId!.Value;
        return (await classifications.SaveSubcategoryAsync(null, categoryId, name)).ExternalId!.Value;
    }

    protected async Task<Guid> CardAsync(string name, int closingDay = 3, int dueDay = 10)
    {
        var result = await Provider.GetRequiredService<IAccountCatalog>().SaveCreditCardAsync(new(null, AccountId, name, CardBrand.Visa, new Money(10000), closingDay, dueDay, true, "green"));
        Assert.True(result.Succeeded, result.Error);
        return result.ExternalId!.Value;
    }

    /// <summary>Despesa fora do cartão. <paramref name="paid"/> falso cria uma pendência.</summary>
    protected async Task<Guid> ExpenseAsync(DateOnly date, decimal amount, bool paid = true, Guid? merchant = null, Guid? subcategory = null)
    {
        var result = await Entries.CreateAsync(new(date, merchant ?? MerchantId, subcategory ?? ExpenseSubcategoryId, AccountId, new Money(amount), IsPaid: paid));
        Assert.True(result.Succeeded, result.Error);
        return result.ExternalId!.Value;
    }

    protected async Task IncomeAsync(DateOnly date, decimal amount, bool received = true)
    {
        var result = await Entries.CreateAsync(new(date, MerchantId, IncomeSubcategoryId, AccountId, new Money(amount), IsPaid: received));
        Assert.True(result.Succeeded, result.Error);
    }

    protected async Task PurchaseAsync(Guid card, DateOnly date, decimal amount, int installments = 1, Guid? merchant = null, Guid? subcategory = null)
    {
        var request = new CreateEntryRequest(date, merchant ?? MerchantId, subcategory ?? ExpenseSubcategoryId, AccountId, new Money(amount), CardExternalId: card);
        var result = installments == 1 ? await Entries.CreateAsync(request) : await Entries.CreateInstallmentsAsync(request, installments);
        Assert.True(result.Succeeded, result.Error);
    }

    protected async Task<IReadOnlyList<NotificationDetails>> NotificationsAsync(NotificationKind kind)
    {
        var inbox = await Inbox.GetInboxAsync();
        var details = new List<NotificationDetails>();
        foreach (var item in inbox.Items.Where(x => x.Kind == kind))
        {
            details.Add((await Inbox.OpenAsync(item.Id))!);
        }

        return details;
    }
}
