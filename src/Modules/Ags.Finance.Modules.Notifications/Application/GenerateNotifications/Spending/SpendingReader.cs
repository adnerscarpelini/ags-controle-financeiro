using Ags.Finance.Modules.Transactions.Contracts;

namespace Ags.Finance.Modules.Notifications.Application.GenerateNotifications.Spending;

/// <summary>
/// Despesas pela data, lidas de <see cref="IEntryCatalog.QueryAsync"/> página a página. Ficam de fora receitas, ajustes de
/// fatura, transferências e ajustes de saldo (que não são lançamentos de despesa) e pagamentos de fatura (que não são despesa).
/// </summary>
internal sealed class SpendingReader(IEntryCatalog entries, IClassificationCatalog classifications) : ISpendingReader
{
    private const int PageSize = 200;

    public async Task<IReadOnlyList<Spending>> ReadAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var rows = new List<EntryDetails>();
        EntryQueryResult result;
        var page = 1;
        do
        {
            result = await entries.QueryAsync(new EntryFilter(FromDate: from, ToDate: to, Kind: CategoryKind.Expense, Page: page, PageSize: PageSize), cancellationToken);
            if (result.Error is not null)
            {
                throw new InvalidOperationException("A consulta de despesas foi recusada.");
            }

            rows.AddRange(result.Entries);
        }
        while (page++ < result.TotalPages);

        var expenses = rows.Where(x => x.Kind == CategoryKind.Expense && !x.IsInvoiceAdjustment).ToList();
        var categories = (await classifications.GetCategoriesAsync(false, cancellationToken)).ToDictionary(x => x.ExternalId, x => x.Name);
        var recurringMerchants = expenses.Where(x => x.RecurringEntryExternalId is not null).Select(x => x.MerchantExternalId).ToHashSet();
        var recurringNames = (await entries.GetRecurringSeriesAsync(cancellationToken))
            .Where(x => x.Kind == CategoryKind.Expense).Select(x => x.MerchantName).ToHashSet(StringComparer.CurrentCultureIgnoreCase);

        return expenses.Select(x => new Spending(
            x.Date,
            Math.Abs(x.Amount.Amount),
            x.CategoryExternalId,
            categories.GetValueOrDefault(x.CategoryExternalId, "Sem categoria"),
            x.MerchantExternalId,
            x.MerchantName,
            x.RecurringEntryExternalId is not null || recurringMerchants.Contains(x.MerchantExternalId) || recurringNames.Contains(x.MerchantName),
            x.CardExternalId is not null,
            x.CardExternalId is null && x.IsEffective ? x.EffectiveDate : null)).ToList();
    }
}
