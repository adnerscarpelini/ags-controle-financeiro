using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Accounts.Contracts;

/// <summary>Consultas somente leitura de bancos, contas, cartões, finais e calendário de fatura.</summary>
public interface IAccountsReadQueries
{
    Task<IReadOnlyList<BankDetails>> GetBanksAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AccountDetails>> GetAccountsAsync(bool activeOnly = false, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CreditCardDetails>> GetCreditCardsAsync(bool activeOnly = false, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CardLastDigitsDetails>> GetCardLastDigitsAsync(Guid cardExternalId, bool activeOnly = false, CancellationToken cancellationToken = default);

    Task<ReferenceMonthSuggestion> CalculateReferenceMonthAsync(DateOnly purchaseDate, Guid? cardExternalId, CancellationToken cancellationToken = default);
}
