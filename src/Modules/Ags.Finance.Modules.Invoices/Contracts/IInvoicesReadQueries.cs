using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Invoices.Contracts;

public sealed record ReadOnlyInvoiceSummary(
    Guid CardExternalId,
    string CardName,
    Guid BankExternalId,
    string BankName,
    Guid SuggestedAccountExternalId,
    bool IsCardActive,
    ReferenceMonth Month,
    InvoiceStatus Status,
    bool IsProjectedInvoice,
    DateOnly ClosingDate,
    DateOnly DueDate,
    Money LaunchedTotal,
    Money InstallmentsTotal,
    Money ForecastTotal,
    Money ProjectedTotal,
    Money PaymentsTotal,
    Money DiscountsTotal,
    Money CashbackAppliedTotal,
    Money RemainingBalance,
    Money ProjectedRemainingBalance,
    Money ExpectedCashback,
    bool CashbackInWholeUnits,
    decimal? CurrentCardCashbackPercent,
    IReadOnlyList<InvoicePaymentDetails> Payments,
    IReadOnlyList<ProjectedEntryDetails> Entries);

public sealed record PurchaseTarget(Guid CardExternalId, string CardName, int ClosingDay, bool IncludesClosingDay, ReferenceMonth Month, DateOnly DueDate);

public sealed record ReadOnlyInvoicesResult(
    IReadOnlyList<ReadOnlyInvoiceSummary> Invoices,
    bool ProjectionComplete,
    string? Error = null);

public sealed record ReadOnlyCashbackInvoice(
    Guid CardExternalId,
    string CardName,
    bool IsCardActive,
    Guid? BankExternalId,
    string? BankName,
    ReferenceMonth Month,
    InvoiceStatus InvoiceStatus,
    Money PurchasesBase,
    Money ExpectedCashback,
    CashbackStatus CashbackStatus,
    Money? ConfirmedReceived,
    Money? RecordedExpected,
    CashbackDestination? Destination,
    decimal? CurrentCardCashbackPercent,
    bool CashbackInWholeUnits);

/// <summary>Consultas puramente de leitura de faturas, limites e cashback para o MCP sem gravar ou fechar ciclos (#198, #210, #211, #214).</summary>
public interface IInvoicesReadQueries
{
    Task<IReadOnlyList<PurchaseTarget>> GetPurchaseTargetsAsync(DateOnly purchaseDate, Guid? cardExternalId, CancellationToken cancellationToken = default);

    Task<ReadOnlyInvoicesResult> GetInvoicesAsync(
        ReferenceMonth? fromMonth,
        ReferenceMonth? toMonth,
        Guid? cardExternalId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CardLimit>> GetCardLimitsAsync(
        Guid? cardExternalId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReadOnlyCashbackInvoice>> GetCashbackInvoicesAsync(
        ReferenceMonth fromMonth,
        ReferenceMonth toMonth,
        Guid? bankExternalId = null,
        Guid? cardExternalId = null,
        CancellationToken cancellationToken = default);
}
