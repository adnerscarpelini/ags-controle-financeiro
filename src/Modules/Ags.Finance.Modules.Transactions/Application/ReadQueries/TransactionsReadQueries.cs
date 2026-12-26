using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Transactions.Application.CreateEntry;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.Modules.Transactions.Domain;
using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Transactions.Application.ReadQueries;

/// <summary>Consultas puras de leitura para MCP sem jamais persistir ocorrências, transferências ou faturas.</summary>
internal sealed class TransactionsReadQueries(
    IEntryStore entryStore,
    IAccountMovementStore movementStore,
    IRecurringTransferStore recurringTransferStore,
    IClassificationStore classificationStore,
    IMerchantStore merchantStore,
    IAccountsReadQueries accounts,
    IReferenceMonthCalculator calendar,
    IInvoiceWriteGuard invoiceGuard,
    TimeProvider clock) : ITransactionsReadQueries
{
    public async Task<ProjectedEntriesResult> GetEntriesWithProjectedRecurrencesAsync(
        DateOnly? fromDate,
        DateOnly? toDate,
        ReferenceMonth? fromMonth,
        ReferenceMonth? toMonth,
        CancellationToken cancellationToken = default)
    {
        var persisted = await entryStore.GetAsync(cancellationToken);
        var adjustments = await entryStore.GetInvoiceAdjustmentsAsync(cancellationToken);
        var purchases = (await entryStore.GetPurchasesAsync(cancellationToken)).ToDictionary(x => x.ExternalId);
        var repetitions = (await entryStore.GetRepetitionsAsync(cancellationToken)).ToDictionary(x => x.ExternalId);
        var definitions = await entryStore.GetRecurringAsync(cancellationToken);
        var recurringById = definitions.ToDictionary(x => x.ExternalId);
        var categories = (await classificationStore.GetCategoriesAsync(cancellationToken)).ToDictionary(x => x.ExternalId);
        var subcategories = (await classificationStore.GetSubcategoriesAsync(cancellationToken)).ToDictionary(x => x.ExternalId);
        var merchants = (await merchantStore.GetAsync(cancellationToken)).ToDictionary(x => x.ExternalId);
        var cashbackPercents = (await accounts.GetCreditCardsAsync(false, cancellationToken))
            .Where(x => x.CashbackPercent is not null)
            .ToDictionary(x => x.ExternalId, x => x.CashbackPercent!.Value);

        var existing = RecurringOccurrencePlanner.ExistingOccurrences(persisted);
        var activeDefinitions = definitions.Where(x => x.IsActive).ToList();
        var planner = new RecurringOccurrencePlanner(calendar, clock);

        var projectedRaw = new List<TransactionEntry>();
        var projectionComplete = true;
        string? projectionError = null;

        if (activeDefinitions.Count > 0)
        {
            if (fromMonth is { } fm && toMonth is { } tm)
            {
                for (var m = fm; m.CompareTo(tm) <= 0; m = m.AddMonths(1))
                {
                    var plan = await planner.PlanAsync(
                        activeDefinitions,
                        existing,
                        new EntryFilter(Month: m),
                        invoiceGuard.CheckRecurringAsync,
                        cancellationToken,
                        cashbackPercents);
                    if (plan.Error is not null)
                    {
                        projectionComplete = false;
                        projectionError = plan.Error;
                        break;
                    }

                    projectedRaw.AddRange(plan.Entries);
                }
            }
            else if ((toDate ?? toMonth?.LastDay) is { } through)
            {
                var plan = await planner.PlanAsync(
                    activeDefinitions,
                    existing,
                    new EntryFilter(FromDate: fromDate, ToDate: through),
                    invoiceGuard.CheckRecurringAsync,
                    cancellationToken,
                    cashbackPercents);
                if (plan.Error is not null)
                {
                    projectionComplete = false;
                    projectionError = plan.Error;
                }
                else
                {
                    projectedRaw.AddRange(plan.Entries);
                }
            }
        }

        var result = new List<ProjectedEntryDetails>(persisted.Count + projectedRaw.Count + adjustments.Count);

        foreach (var entry in persisted)
        {
            result.Add(MapEntry(entry, isProjected: false, purchases, repetitions, recurringById, categories, subcategories, merchants));
        }

        foreach (var entry in projectedRaw)
        {
            result.Add(MapEntry(entry, isProjected: true, purchases, repetitions, recurringById, categories, subcategories, merchants));
        }

        foreach (var adjustment in adjustments)
        {
            var entryDetails = new EntryDetails(
                adjustment.ExternalId,
                adjustment.Date,
                adjustment.Month,
                Guid.Empty,
                "Ajuste de fatura",
                Guid.Empty,
                Guid.Empty,
                "Ajuste de fatura",
                adjustment.AccountExternalId,
                Contracts.CategoryKind.Expense,
                -adjustment.ExpenseDifference,
                string.Empty,
                IsEffective: true,
                EffectiveDate: adjustment.Date,
                EffectiveAt: adjustment.CreatedAt,
                CardExternalId: adjustment.CardExternalId,
                IsInvoiceAdjustment: true);

            result.Add(new ProjectedEntryDetails(
                entryDetails,
                IsProjected: false,
                Origin: "invoice_adjustment",
                CategoryName: "Ajuste de fatura",
                SubcategoryName: "Ajuste de fatura",
                IsCategoryActive: true,
                IsSubcategoryActive: true));
        }

        return new ProjectedEntriesResult(result, projectionComplete, projectionError);
    }

    public async Task<AnalyticalExtractResult> GetAnalyticalExtractAsync(
        AnalyticalExtractFilter filter,
        CancellationToken cancellationToken = default)
    {
        if (filter.Basis == AnalyticalTemporalBasis.PurchaseDate)
        {
            if (filter.FromDate is null || filter.ToDate is null)
            {
                return EmptyError("Informe 'fromDate' e 'toDate' para a base por data da compra.");
            }

            if (filter.FromMonth is not null || filter.ToMonth is not null)
            {
                return EmptyError("Informe apenas uma base temporal por consulta (datas ou meses de referência).");
            }
        }
        else
        {
            if (filter.FromMonth is null || filter.ToMonth is null)
            {
                return EmptyError("Informe 'fromMonth' e 'toMonth' para a base por mês de referência.");
            }

            if (filter.FromDate is not null || filter.ToDate is not null)
            {
                return EmptyError("Informe apenas uma base temporal por consulta (datas ou meses de referência).");
            }
        }

        Guid? resolvedCategoryId = filter.CategoryExternalId;
        Guid? resolvedSubcategoryId = filter.SubcategoryExternalId;
        if (!string.IsNullOrWhiteSpace(filter.CategoryPath))
        {
            var pathError = await ResolveCategoryPathAsync(filter.CategoryPath, cancellationToken);
            if (pathError.Error is not null)
            {
                return EmptyError(pathError.Error);
            }

            resolvedCategoryId ??= pathError.CategoryId;
            resolvedSubcategoryId ??= pathError.SubcategoryId;
        }

        var loaded = await GetEntriesWithProjectedRecurrencesAsync(
            filter.FromDate,
            filter.ToDate,
            filter.FromMonth,
            filter.ToMonth,
            cancellationToken);

        var filtered = loaded.Entries.Where(item => Matches(item, filter, resolvedCategoryId, resolvedSubcategoryId))
            .OrderBy(item => filter.Basis == AnalyticalTemporalBasis.PurchaseDate ? item.Entry.Date : item.Entry.Month.FirstDay)
            .ThenBy(item => item.Entry.Date)
            .ThenBy(item => item.Entry.ExternalId)
            .ToArray();

        decimal regIncome = 0, projIncome = 0, regExpenses = 0, projExpenses = 0, adjustments = 0;

        foreach (var item in filtered)
        {
            if (item.Entry.IsInvoiceAdjustment)
            {
                // Amount em ajuste é negativo para despesa adicional e positivo para crédito/redução.
                var expenseImpact = -item.Entry.Amount.Amount;
                adjustments += expenseImpact;
                regExpenses += expenseImpact;
                continue;
            }

            if (item.Entry.Kind == Contracts.CategoryKind.Income)
            {
                if (item.IsProjected)
                {
                    projIncome += item.Entry.Amount.Amount;
                }
                else
                {
                    regIncome += item.Entry.Amount.Amount;
                }
            }
            else
            {
                var positiveExpense = -item.Entry.Amount.Amount;
                if (item.IsProjected)
                {
                    projExpenses += positiveExpense;
                }
                else
                {
                    regExpenses += positiveExpense;
                }
            }
        }

        return new AnalyticalExtractResult(
            filtered,
            new Money(regIncome),
            new Money(projIncome),
            new Money(regExpenses),
            new Money(projExpenses),
            new Money(adjustments),
            loaded.ProjectionComplete,
            loaded.Error);
    }

    public async Task<ProjectedTransfersResult> GetProjectedRecurringTransfersAsync(
        DateOnly? from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        if (from > to)
        {
            return new ProjectedTransfersResult([], "O intervalo informado para transferências recorrentes está invertido.");
        }

        var seriesList = await recurringTransferStore.GetSeriesAsync(cancellationToken);
        var persisted = await recurringTransferStore.GetOccurrencesAsync(cancellationToken);

        var existingKeys = persisted
            .Select(o => (o.RecurringTransferExternalId, o.OccurrenceMonth))
            .ToHashSet();

        var results = new List<ProjectedTransferOccurrence>();

        foreach (var occ in persisted)
        {
            if ((from is null || occ.Date >= from) && occ.Date <= to)
            {
                results.Add(new ProjectedTransferOccurrence(
                    occ.ExternalId,
                    occ.RecurringTransferExternalId,
                    ReferenceMonth.FromDate(occ.OccurrenceMonth),
                    occ.Date,
                    occ.SourceAccountExternalId,
                    occ.DestinationAccountExternalId,
                    occ.Amount,
                    occ.IsConfirmed,
                    IsProjected: false,
                    occ.OperationExternalId));
            }
        }

        var endMonth = new DateOnly(to.Year, to.Month, 1);

        foreach (var series in seriesList.Where(s => s.IsActive))
        {
            var startMonth = from is { } lower && lower > series.StartMonth
                ? new DateOnly(lower.Year, lower.Month, 1)
                : series.StartMonth;
            for (var month = startMonth; month <= endMonth; month = month.AddMonths(1))
            {
                if (!series.Includes(month) || existingKeys.Contains((series.ExternalId, month)))
                {
                    continue;
                }

                var date = EntryCatalog.OccurrenceDate(month, series.Day);
                if (date < from || date > to)
                {
                    continue;
                }

                results.Add(new ProjectedTransferOccurrence(
                    OccurrenceExternalId: null,
                    series.ExternalId,
                    ReferenceMonth.FromDate(month),
                    date,
                    series.SourceAccountExternalId,
                    series.DestinationAccountExternalId,
                    series.Amount,
                    IsConfirmed: false,
                    IsProjected: true));
            }
        }

        return new ProjectedTransfersResult(
            results.OrderBy(r => r.Date).ThenBy(r => r.SeriesExternalId).ToArray());
    }

    public async Task<IReadOnlyList<AccountMovementDetails>> GetConfirmedMovementsAsync(
        Guid? accountExternalId = null,
        CancellationToken cancellationToken = default)
    {
        var all = await movementStore.GetAsync(cancellationToken);
        return all
            .Where(m => accountExternalId is null || m.AccountExternalId == accountExternalId.Value)
            .OrderBy(m => m.Date)
            .ThenBy(m => m.Id)
            .Select(m => new AccountMovementDetails(
                m.ExternalId,
                m.OperationExternalId,
                m.AccountExternalId,
                m.Date,
                m.Amount,
                (Contracts.AccountMovementKind)m.Kind,
                m.CreatedAt,
                m.Kind == Domain.AccountMovementKind.BalanceAdjustment ? m.TargetBalance : null))
            .ToArray();
    }

    public async Task<AccountBalance?> GetEffectiveAccountBalanceAsync(
        Guid accountExternalId,
        DateOnly referenceDate,
        CancellationToken cancellationToken = default)
    {
        var account = (await accounts.GetAccountsAsync(false, cancellationToken))
            .FirstOrDefault(x => x.ExternalId == accountExternalId);
        if (account is null)
        {
            return null;
        }

        var opening = account.OpeningDate is null || account.OpeningDate <= referenceDate
            ? account.OpeningBalance
            : Money.Zero;

        var entries = await entryStore.GetAsync(cancellationToken);
        var entrySum = entries
            .Where(x => x.AccountExternalId == accountExternalId
                && x.CardExternalId is null
                && x.IsEffective
                && x.EffectiveDate <= referenceDate
                && (account.OpeningDate is null || x.EffectiveDate >= account.OpeningDate))
            .Sum(x => x.Amount.Amount);

        var movements = await movementStore.GetAsync(cancellationToken);
        var movementSum = movements
            .Where(x => x.AccountExternalId == accountExternalId
                && x.Date <= referenceDate
                && (account.OpeningDate is null || x.Date >= account.OpeningDate))
            .Sum(x => x.Amount.Amount);

        return new AccountBalance(accountExternalId, referenceDate, opening, opening + new Money(entrySum + movementSum));
    }

    private async Task<(Guid? CategoryId, Guid? SubcategoryId, string? Error)> ResolveCategoryPathAsync(
        string rawPath,
        CancellationToken cancellationToken)
    {
        var categories = await classificationStore.GetCategoriesAsync(cancellationToken);
        var subcategories = await classificationStore.GetSubcategoriesAsync(cancellationToken);
        var trimmed = rawPath.Trim();

        if (trimmed.Contains('/', StringComparison.Ordinal))
        {
            var parts = trimmed.Split('/', 2, StringSplitOptions.TrimEntries);
            var catMatches = categories
                .Where(c => string.Equals(c.Name, parts[0], StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (catMatches.Count == 0)
            {
                return (null, null, $"Categoria '{parts[0]}' não encontrada.");
            }

            var subMatches = subcategories
                .Where(s => catMatches.Any(c => c.ExternalId == s.CategoryExternalId)
                    && string.Equals(s.Name, parts[1], StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (subMatches.Count == 0)
            {
                return (null, null, $"Subcategoria '{parts[1]}' não encontrada em '{parts[0]}'.");
            }

            if (subMatches.Count > 1)
            {
                return (null, null, $"O caminho '{trimmed}' é ambíguo. Informe o identificador externo ou o caminho completo.");
            }

            return (subMatches[0].CategoryExternalId, subMatches[0].ExternalId, null);
        }

        var matchedCats = categories
            .Where(c => string.Equals(c.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var matchedSubs = subcategories
            .Where(s => string.Equals(s.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matchedCats.Count == 1 && matchedSubs.Count == 0)
        {
            return (matchedCats[0].ExternalId, null, null);
        }

        if (matchedSubs.Count == 1 && matchedCats.Count == 0)
        {
            return (matchedSubs[0].CategoryExternalId, matchedSubs[0].ExternalId, null);
        }

        if (matchedCats.Count + matchedSubs.Count > 1)
        {
            return (null, null, $"O nome '{trimmed}' corresponde a mais de uma categoria ou subcategoria. Informe no formato 'Categoria / Subcategoria'.");
        }

        return (null, null, $"Classificação '{trimmed}' não encontrada.");
    }

    private static bool Matches(
        ProjectedEntryDetails item,
        AnalyticalExtractFilter filter,
        Guid? resolvedCategoryId,
        Guid? resolvedSubcategoryId)
    {
        var entry = item.Entry;

        if (filter.Basis == AnalyticalTemporalBasis.PurchaseDate)
        {
            if (entry.IsInvoiceAdjustment)
            {
                var monthStart = entry.Month.FirstDay;
                var monthEnd = new DateOnly(entry.Month.Year, entry.Month.Month, DateTime.DaysInMonth(entry.Month.Year, entry.Month.Month));
                if (monthEnd < filter.FromDate!.Value || monthStart > filter.ToDate!.Value)
                {
                    return false;
                }
            }
            else if (entry.Date < filter.FromDate!.Value || entry.Date > filter.ToDate!.Value)
            {
                return false;
            }
        }
        else
        {
            if (entry.Month.CompareTo(filter.FromMonth!.Value) < 0 || entry.Month.CompareTo(filter.ToMonth!.Value) > 0)
            {
                return false;
            }
        }

        if (filter.Kind is { } kind && entry.Kind != kind)
        {
            return false;
        }

        if (resolvedCategoryId is { } catId && entry.CategoryExternalId != catId)
        {
            return false;
        }

        if (resolvedSubcategoryId is { } subId && entry.SubcategoryExternalId != subId)
        {
            return false;
        }

        if (filter.AccountExternalId is { } accId && entry.AccountExternalId != accId)
        {
            return false;
        }

        if (filter.CardExternalId is { } cardId && entry.CardExternalId != cardId)
        {
            return false;
        }

        if (filter.PaymentMedium == PaymentMediumFilter.CardOnly && entry.CardExternalId is null)
        {
            return false;
        }

        if (filter.PaymentMedium == PaymentMediumFilter.NonCardOnly && entry.CardExternalId is not null)
        {
            return false;
        }

        if (filter.IsEffective is { } effective && entry.IsEffective != effective)
        {
            return false;
        }

        if (filter.Recurrence == RecurrenceFilterMode.FixedOnly && entry.RecurringEntryExternalId is null)
        {
            return false;
        }

        if (filter.Recurrence == RecurrenceFilterMode.NonFixedOnly && entry.RecurringEntryExternalId is not null)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(filter.Origin)
            && !string.Equals(item.Origin, filter.Origin, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(filter.Text)
            && !entry.MerchantName.Contains(filter.Text, StringComparison.OrdinalIgnoreCase)
            && !entry.Classification.Contains(filter.Text, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private static ProjectedEntryDetails MapEntry(
        TransactionEntry entry,
        bool isProjected,
        Dictionary<Guid, InstallmentPurchase> purchases,
        Dictionary<Guid, EntryRepetition> repetitions,
        Dictionary<Guid, RecurringEntry> recurringById,
        Dictionary<Guid, Category> categories,
        Dictionary<Guid, Subcategory> subcategories,
        Dictionary<Guid, Merchant> merchants)
    {
        var subcategory = subcategories.GetValueOrDefault(entry.SubcategoryExternalId);
        var category = subcategory is not null ? categories.GetValueOrDefault(subcategory.CategoryExternalId) : null;
        var merchant = merchants.GetValueOrDefault(entry.MerchantExternalId);

        var categoryName = category?.Name ?? "Sem categoria";
        var subcategoryName = subcategory?.Name ?? "Sem subcategoria";
        var classification = $"{categoryName} / {subcategoryName}";

        var reimbursement = entry.ReimbursementPersonExternalId is { } person && entry.ReimbursementPercent is { } percent
            ? new EntryReimbursement(person, percent)
            : null;

        var details = new EntryDetails(
            entry.ExternalId,
            entry.Date,
            entry.Month,
            entry.MerchantExternalId,
            merchant?.Name ?? string.Empty,
            entry.SubcategoryExternalId,
            category?.ExternalId ?? Guid.Empty,
            classification,
            entry.AccountExternalId,
            (Contracts.CategoryKind)entry.Kind,
            entry.Amount,
            entry.Details,
            entry.IsEffective,
            entry.EffectiveDate,
            entry.EffectiveAt,
            entry.CardExternalId,
            entry.CardLastDigitsExternalId,
            entry.InstallmentPurchaseExternalId,
            entry.InstallmentNumber,
            entry.InstallmentPurchaseExternalId is { } purchaseId && purchases.TryGetValue(purchaseId, out var purchase) ? purchase.Count : null,
            entry.RecurringEntryExternalId,
            entry.OccurrenceMonth,
            IsInvoiceAdjustment: false,
            Reimbursement: reimbursement,
            RepetitionExternalId: entry.RepetitionExternalId,
            RepetitionNumber: entry.RepetitionNumber,
            RepetitionCount: entry.RepetitionExternalId is { } repId && repetitions.TryGetValue(repId, out var rep) ? rep.Count : null,
            CashbackPercent: entry.CashbackPercent,
            ExpectedCashback: entry.ExpectedCashback);

        var origin = entry.RecurringEntryExternalId is not null
            ? (isProjected ? "recurring_projected" : "recurring_registered")
            : entry.InstallmentPurchaseExternalId is not null
                ? "installment"
                : entry.RepetitionExternalId is not null
                    ? "repetition"
                    : "single";

        int? recurringDay = entry.RecurringEntryExternalId is { } recId && recurringById.TryGetValue(recId, out var rec)
            ? rec.Day
            : null;

        return new ProjectedEntryDetails(
            details,
            isProjected,
            origin,
            categoryName,
            subcategoryName,
            category?.IsActive ?? false,
            subcategory?.IsActive ?? false,
            recurringDay);
    }

    private static AnalyticalExtractResult EmptyError(string error)
    {
        return new AnalyticalExtractResult([], Money.Zero, Money.Zero, Money.Zero, Money.Zero, Money.Zero, false, error);
    }
}
