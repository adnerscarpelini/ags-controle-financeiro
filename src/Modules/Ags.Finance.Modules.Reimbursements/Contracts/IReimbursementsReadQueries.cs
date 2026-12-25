using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Reimbursements.Contracts;

public sealed record SharedExpenseReadItem(
    Guid EntryExternalId,
    Guid CardExternalId,
    Guid? CardLastDigitsExternalId,
    ReferenceMonth Month,
    DateOnly Date,
    string Description,
    Money GrossAmount,
    Guid? PersonExternalId,
    string? PersonName,
    decimal? ReimbursementPercent,
    Money ExpectedReimbursement,
    Money ReceivedReimbursement,
    Money PendingReimbursement,
    ReimbursementStatus? Status,
    bool IsProjected);

public sealed record SharedPersonSummary(
    Guid ExternalId,
    string Name,
    decimal DefaultPercent,
    bool IsActive);

/// <summary>Consultas puramente de leitura de gastos compartilhados e reembolsos para o MCP (#213).</summary>
public interface IReimbursementsReadQueries
{
    Task<IReadOnlyList<SharedPersonSummary>> GetPeopleAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SharedExpenseReadItem>> GetSharedCardExpensesAsync(
        ReferenceMonth fromMonth,
        ReferenceMonth toMonth,
        Guid? cardExternalId = null,
        Guid? personExternalId = null,
        Guid? cardLastDigitsExternalId = null,
        CancellationToken cancellationToken = default);
}
