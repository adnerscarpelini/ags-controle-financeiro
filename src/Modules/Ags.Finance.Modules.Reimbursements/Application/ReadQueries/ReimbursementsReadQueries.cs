using Ags.Finance.Modules.Reimbursements.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Reimbursements.Application.ReadQueries;

/// <summary>Consulta somente leitura de compras compartilhadas e reembolsos por pessoa/fatura/final (#213).</summary>
internal sealed class ReimbursementsReadQueries(
    IReimbursementStore store,
    ITransactionsReadQueries transactions) : IReimbursementsReadQueries
{
    public async Task<IReadOnlyList<SharedPersonSummary>> GetPeopleAsync(CancellationToken cancellationToken = default)
    {
        var people = await store.GetPeopleAsync(cancellationToken);
        return people
            .OrderBy(p => p.Name, StringComparer.CurrentCulture)
            .Select(p => new SharedPersonSummary(p.ExternalId, p.Name, p.DefaultPercent, true))
            .ToArray();
    }

    public async Task<IReadOnlyList<SharedExpenseReadItem>> GetSharedCardExpensesAsync(
        ReferenceMonth fromMonth,
        ReferenceMonth toMonth,
        Guid? cardExternalId = null,
        Guid? personExternalId = null,
        Guid? cardLastDigitsExternalId = null,
        CancellationToken cancellationToken = default)
    {
        var peopleById = (await store.GetPeopleAsync(cancellationToken)).ToDictionary(p => p.ExternalId);
        var receiptsById = (await store.GetReceiptsAsync(cancellationToken)).ToDictionary(r => r.ExternalId);
        var receiptItemsByEntryId = (await store.GetReceiptItemsAsync(cancellationToken))
            .GroupBy(i => i.ExpenseEntryExternalId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var loaded = await transactions.GetEntriesWithProjectedRecurrencesAsync(
            null,
            null,
            fromMonth,
            toMonth,
            cancellationToken);

        var items = new List<SharedExpenseReadItem>();
        foreach (var projected in loaded.Entries)
        {
            var entry = projected.Entry;
            if (entry.CardExternalId is null || entry.Kind != CategoryKind.Expense || entry.IsInvoiceAdjustment)
            {
                continue;
            }

            if (entry.Month.CompareTo(fromMonth) < 0 || entry.Month.CompareTo(toMonth) > 0)
            {
                continue;
            }

            if (cardExternalId is { } targetCard && entry.CardExternalId != targetCard)
            {
                continue;
            }

            var hasReimbursement = entry.Reimbursement is not null;
            var matchesPerson = personExternalId is null || entry.Reimbursement?.PersonExternalId == personExternalId.Value;
            var matchesDigits = cardLastDigitsExternalId is null || entry.CardLastDigitsExternalId == cardLastDigitsExternalId.Value;

            // Se nem pessoa nem final foram filtrados, traz apenas despesas com reembolso atribuído.
            if (personExternalId is null && cardLastDigitsExternalId is null && !hasReimbursement)
            {
                continue;
            }

            // Se ambos foram informados, inclui união sem duplicar (respeitando cada filtro quando só um foi dado).
            if (personExternalId is not null && cardLastDigitsExternalId is not null)
            {
                if (!matchesPerson && !matchesDigits)
                {
                    continue;
                }
            }
            else if (!matchesPerson || !matchesDigits)
            {
                continue;
            }

            var gross = new Money(Math.Abs(entry.Amount.Amount));
            var reimb = entry.Reimbursement;
            var person = reimb is not null ? peopleById.GetValueOrDefault(reimb.PersonExternalId) : null;
            var expected = reimb is not null
                ? new Money(decimal.Round(gross.Amount * (reimb.Percent / 100m), 2, MidpointRounding.AwayFromZero))
                : Money.Zero;

            var receiptItems = receiptItemsByEntryId.GetValueOrDefault(entry.ExternalId);
            var isReceived = receiptItems is { Count: > 0 } && receiptItems.Any(ri => receiptsById.ContainsKey(ri.ReceiptExternalId));
            var receivedAmount = isReceived
                ? new Money(receiptItems!.Where(ri => receiptsById.ContainsKey(ri.ReceiptExternalId)).Sum(ri => ri.Received.Amount))
                : Money.Zero;

            // Regra de reembolso: receber menos que o esperado encerra o item; diferença não vira pendência.
            var pendingAmount = reimb is null || isReceived ? Money.Zero : expected;
            ReimbursementStatus? status = reimb is null
                ? null
                : isReceived
                    ? ReimbursementStatus.Received
                    : ReimbursementStatus.Pending;

            items.Add(new SharedExpenseReadItem(
                entry.ExternalId,
                entry.CardExternalId.Value,
                entry.CardLastDigitsExternalId,
                entry.Month,
                entry.Date,
                entry.MerchantName,
                gross,
                reimb?.PersonExternalId,
                person?.Name,
                reimb?.Percent,
                expected,
                receivedAmount,
                pendingAmount,
                status,
                projected.IsProjected));
        }

        return items.OrderBy(i => i.Month).ThenBy(i => i.Date).ThenBy(i => i.EntryExternalId).ToArray();
    }
}
