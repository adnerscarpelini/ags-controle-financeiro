using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Accounts.Application.ReadQueries;

internal sealed class AccountsReadQueries(
    IAccountCatalog accounts,
    ICardLastDigitsCatalog cardLastDigits,
    IReferenceMonthCalculator calendar) : IAccountsReadQueries
{
    public Task<IReadOnlyList<BankDetails>> GetBanksAsync(CancellationToken cancellationToken = default)
        => accounts.GetBanksAsync(cancellationToken);

    public Task<IReadOnlyList<AccountDetails>> GetAccountsAsync(bool activeOnly = false, CancellationToken cancellationToken = default)
        => accounts.GetAccountsAsync(activeOnly, cancellationToken);

    public Task<IReadOnlyList<CreditCardDetails>> GetCreditCardsAsync(bool activeOnly = false, CancellationToken cancellationToken = default)
        => accounts.GetCreditCardsAsync(activeOnly, cancellationToken);

    public Task<IReadOnlyList<CardLastDigitsDetails>> GetCardLastDigitsAsync(Guid cardExternalId, bool activeOnly = false, CancellationToken cancellationToken = default)
        => cardLastDigits.GetAsync(cardExternalId, activeOnly, cancellationToken);

    public Task<ReferenceMonthSuggestion> CalculateReferenceMonthAsync(DateOnly purchaseDate, Guid? cardExternalId, CancellationToken cancellationToken = default)
        => calendar.CalculateAsync(purchaseDate, cardExternalId, cancellationToken);
}
