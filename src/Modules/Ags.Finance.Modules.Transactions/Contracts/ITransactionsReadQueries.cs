using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Transactions.Contracts;

public enum AnalyticalTemporalBasis
{
    PurchaseDate,
    InvoiceReference,
}

public enum PaymentMediumFilter
{
    All,
    CardOnly,
    NonCardOnly,
}

public enum RecurrenceFilterMode
{
    All,
    FixedOnly,
    NonFixedOnly,
}

public sealed record ProjectedEntryDetails(
    EntryDetails Entry,
    bool IsProjected,
    string Origin,
    string CategoryName,
    string SubcategoryName,
    bool IsCategoryActive,
    bool IsSubcategoryActive,
    int? RecurringDay = null);

public sealed record ProjectedEntriesResult(
    IReadOnlyList<ProjectedEntryDetails> Entries,
    bool ProjectionComplete,
    string? Error = null);

public sealed record AnalyticalExtractFilter(
    AnalyticalTemporalBasis Basis,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    ReferenceMonth? FromMonth = null,
    ReferenceMonth? ToMonth = null,
    CategoryKind? Kind = null,
    Guid? CategoryExternalId = null,
    Guid? SubcategoryExternalId = null,
    string? CategoryPath = null,
    Guid? AccountExternalId = null,
    Guid? CardExternalId = null,
    PaymentMediumFilter PaymentMedium = PaymentMediumFilter.All,
    bool? IsEffective = null,
    RecurrenceFilterMode Recurrence = RecurrenceFilterMode.All,
    string? Origin = null,
    string? Text = null);

public sealed record AnalyticalExtractResult(
    IReadOnlyList<ProjectedEntryDetails> Items,
    Money RegisteredIncome,
    Money ProjectedIncome,
    Money RegisteredExpenses,
    Money ProjectedExpenses,
    Money InvoiceAdjustments,
    bool ProjectionComplete,
    string? Error = null)
{
    public Money TotalIncome => RegisteredIncome + ProjectedIncome;

    public Money TotalExpenses => RegisteredExpenses + ProjectedExpenses;

    public Money NetResult => TotalIncome - TotalExpenses;
}

public sealed record ProjectedTransferOccurrence(
    Guid? OccurrenceExternalId,
    Guid SeriesExternalId,
    ReferenceMonth Month,
    DateOnly Date,
    Guid SourceAccountExternalId,
    Guid DestinationAccountExternalId,
    Money Amount,
    bool IsConfirmed,
    bool IsProjected,
    Guid? OperationExternalId = null);

public sealed record ProjectedTransfersResult(
    IReadOnlyList<ProjectedTransferOccurrence> Occurrences,
    string? Error = null);

/// <summary>Consultas puramente de leitura de lançamentos, projeções de recorrências, transferências e saldos (#187, #188, #199).</summary>
public interface ITransactionsReadQueries
{
    Task<ProjectedEntriesResult> GetEntriesWithProjectedRecurrencesAsync(
        DateOnly? fromDate,
        DateOnly? toDate,
        ReferenceMonth? fromMonth,
        ReferenceMonth? toMonth,
        CancellationToken cancellationToken = default);

    Task<AnalyticalExtractResult> GetAnalyticalExtractAsync(
        AnalyticalExtractFilter filter,
        CancellationToken cancellationToken = default);

    Task<ProjectedTransfersResult> GetProjectedRecurringTransfersAsync(
        DateOnly? from,
        DateOnly to,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AccountMovementDetails>> GetConfirmedMovementsAsync(
        Guid? accountExternalId = null,
        CancellationToken cancellationToken = default);

    Task<AccountBalance?> GetEffectiveAccountBalanceAsync(
        Guid accountExternalId,
        DateOnly referenceDate,
        CancellationToken cancellationToken = default);
}
