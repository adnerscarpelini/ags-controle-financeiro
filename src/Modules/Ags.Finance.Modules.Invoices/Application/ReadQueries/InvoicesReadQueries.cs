using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Invoices.Contracts;
using Ags.Finance.Modules.Invoices.Domain;
using Ags.Finance.Modules.Preferences.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Invoices.Application.ReadQueries;

/// <summary>Composição somente leitura de faturas, limites e cashback sem jamais gravar ocorrências ou fechar ciclos (#198).</summary>
internal sealed class InvoicesReadQueries(
    ITransactionsReadQueries transactions,
    IAccountsReadQueries accounts,
    IInvoiceStore store,
    IPreferences preferences,
    TimeProvider clock) : IInvoicesReadQueries
{
    public async Task<IReadOnlyList<PurchaseTarget>> GetPurchaseTargetsAsync(DateOnly purchaseDate, Guid? cardExternalId, CancellationToken cancellationToken = default)
    {
        var cards = await accounts.GetCreditCardsAsync(false, cancellationToken);
        var states = (await store.GetAsync(cancellationToken)).ToLookup(x => x.CardExternalId);
        var targets = new List<PurchaseTarget>();
        foreach (var card in cards.Where(c => cardExternalId is null || c.ExternalId == cardExternalId))
        {
            var calculated = await accounts.CalculateReferenceMonthAsync(purchaseDate, card.ExternalId, cancellationToken);
            if (calculated.Month is not { } month) { continue; }

            var byMonth = states[card.ExternalId].ToDictionary(x => x.Month);
            if (InvoiceCalendar.FirstOpenMonth(month, byMonth, card, clock) is not { } suggested) { continue; }
            targets.Add(new PurchaseTarget(card.ExternalId, card.Name, card.ClosingDay, card.IncludesClosingDay,
                suggested, InvoiceClosingDate.DueDate(suggested, card.DueDay)));
        }

        return targets;
    }

    public async Task<ReadOnlyInvoicesResult> GetInvoicesAsync(
        ReferenceMonth? fromMonth,
        ReferenceMonth? toMonth,
        Guid? cardExternalId = null,
        CancellationToken cancellationToken = default)
    {
        var cards = (await accounts.GetCreditCardsAsync(false, cancellationToken)).ToDictionary(x => x.ExternalId);
        if (cardExternalId is { } requestedCard && !cards.ContainsKey(requestedCard))
        {
            return new ReadOnlyInvoicesResult([], true, "Cartão não encontrado.");
        }

        var accountsById = (await accounts.GetAccountsAsync(false, cancellationToken)).ToDictionary(x => x.ExternalId);
        var banksById = (await accounts.GetBanksAsync(cancellationToken)).ToDictionary(x => x.ExternalId);

        var loaded = await transactions.GetEntriesWithProjectedRecurrencesAsync(
            null,
            null,
            fromMonth,
            toMonth,
            cancellationToken);

        var states = (await store.GetAsync(cancellationToken)).ToDictionary(x => (x.CardExternalId, x.Month));
        var statesById = states.Values.ToDictionary(x => x.ExternalId);
        var rawPayments = await store.GetPaymentsAsync(cancellationToken);

        var paymentsByKey = rawPayments
            .Where(p => statesById.ContainsKey(p.InvoiceExternalId))
            .GroupBy(p =>
            {
                var inv = statesById[p.InvoiceExternalId];
                return (inv.CardExternalId, inv.Month);
            })
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<InvoicePaymentDetails>)g.Select(p =>
                {
                    var inv = statesById[p.InvoiceExternalId];
                    return new InvoicePaymentDetails(
                        p.ExternalId,
                        p.ConfirmationId,
                        inv.CardExternalId,
                        inv.Month,
                        p.Date,
                        p.Amount,
                        (Contracts.InvoicePaymentKind)p.Kind,
                        p.AccountExternalId,
                        p.Details,
                        p.CreatedAt,
                        p.UndoneAt,
                        p.CashbackReceiptExternalId);
                }).ToArray());

        var cardEntries = loaded.Entries
            .Where(e => e.Entry.CardExternalId is not null
                && (cardExternalId is null || e.Entry.CardExternalId == cardExternalId.Value)
                && (fromMonth is null || e.Entry.Month.CompareTo(fromMonth.Value) >= 0)
                && (toMonth is null || e.Entry.Month.CompareTo(toMonth.Value) <= 0))
            .GroupBy(e => (CardExternalId: e.Entry.CardExternalId!.Value, e.Entry.Month))
            .ToDictionary(g => g.Key, g => g.ToList());

        var relevantStateKeys = states.Keys
            .Where(k => (cardExternalId is null || k.CardExternalId == cardExternalId.Value)
                && (fromMonth is null || k.Month.CompareTo(fromMonth.Value) >= 0)
                && (toMonth is null || k.Month.CompareTo(toMonth.Value) <= 0));

        var allKeys = cardEntries.Keys.Union(relevantStateKeys)
            .Where(k => cards.ContainsKey(k.CardExternalId))
            .OrderBy(k => k.Month)
            .ThenBy(k => cards[k.CardExternalId].Name, StringComparer.CurrentCulture)
            .ToList();

        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var sumUpfront = (await preferences.GetAsync(cancellationToken)).RecurringInvoices == RecurringInvoiceMode.SumUpfront;

        var summaries = new List<ReadOnlyInvoiceSummary>(allKeys.Count);
        foreach (var key in allKeys)
        {
            var card = cards[key.CardExternalId];
            var account = accountsById.GetValueOrDefault(card.AccountExternalId);
            var bank = account is not null ? banksById.GetValueOrDefault(account.BankExternalId) : null;

            var items = cardEntries.GetValueOrDefault(key) ?? [];
            var state = states.GetValueOrDefault(key);
            var dates = new InvoiceDates(InvoiceClosingDate.Date(key.Month, card.ClosingDay, card.DueDay), InvoiceClosingDate.DueDate(key.Month, card.DueDay));

            // Resolve situação em memória na data de corte sem gravar fechamento.
            var status = InvoiceCalendar.Status(key.Month, state, card, clock);
            var isProjectedInvoice = state is null && items.All(i => i.IsProjected);

            var forecastItems = status == Contracts.InvoiceStatus.Open
                ? items.Where(i => i.IsProjected || (i.Entry.RecurringEntryExternalId is not null && i.Entry.Date > today)).ToList()
                : [];
            var forecastSet = forecastItems.ToHashSet();

            var launchedAmount = -items.Where(i => !forecastSet.Contains(i)).Sum(i => i.Entry.Amount.Amount);
            var installmentsAmount = -items.Where(i => i.Entry.InstallmentPurchaseExternalId is not null).Sum(i => i.Entry.Amount.Amount);
            var forecastAmount = -forecastItems.Sum(i => i.Entry.Amount.Amount);
            var projectedTotal = launchedAmount + forecastAmount;

            var history = paymentsByKey.GetValueOrDefault(key) ?? [];
            var paymentsTotal = history
                .Where(p => p.Kind == Contracts.InvoicePaymentKind.Payment && p.UndoneAt is null)
                .Sum(p => p.Amount.Amount);
            var discountsTotal = history
                .Where(p => p.Kind == Contracts.InvoicePaymentKind.Discount)
                .Sum(p => p.Amount.Amount);
            var cashbackAppliedTotal = history
                .Where(p => p.Kind == Contracts.InvoicePaymentKind.Cashback)
                .Sum(p => p.Amount.Amount);

            var deductions = paymentsTotal + discountsTotal + cashbackAppliedTotal;
            var remaining = (sumUpfront ? projectedTotal : launchedAmount) - deductions;
            var projectedRemaining = projectedTotal - deductions;

            var rawExpectedCashback = Math.Max(
                0m,
                items.Where(i => !i.Entry.IsInvoiceAdjustment).Sum(i => i.Entry.ExpectedCashback.Amount));
            var expectedCashback = new Money(card.CashbackInWholeUnits ? Math.Floor(rawExpectedCashback) : rawExpectedCashback);

            summaries.Add(new ReadOnlyInvoiceSummary(
                card.ExternalId,
                card.Name,
                bank?.ExternalId ?? Guid.Empty,
                bank?.Name ?? "Instituição indisponível",
                card.AccountExternalId,
                card.IsActive,
                key.Month,
                status,
                isProjectedInvoice,
                dates.ClosingDate,
                dates.DueDate,
                new Money(launchedAmount),
                new Money(installmentsAmount),
                new Money(forecastAmount),
                new Money(projectedTotal),
                new Money(paymentsTotal),
                new Money(discountsTotal),
                new Money(cashbackAppliedTotal),
                new Money(remaining),
                new Money(projectedRemaining),
                expectedCashback,
                card.CashbackInWholeUnits,
                card.CashbackPercent,
                history,
                items));
        }

        return new ReadOnlyInvoicesResult(summaries, loaded.ProjectionComplete, loaded.Error);
    }

    public async Task<IReadOnlyList<CardLimit>> GetCardLimitsAsync(
        Guid? cardExternalId = null,
        CancellationToken cancellationToken = default)
    {
        var cards = (await accounts.GetCreditCardsAsync(false, cancellationToken))
            .Where(c => cardExternalId is null || c.ExternalId == cardExternalId.Value)
            .OrderBy(c => c.Name, StringComparer.CurrentCulture)
            .ToList();

        if (cards.Count == 0)
        {
            return [];
        }

        var composed = await GetInvoicesAsync(null, null, cardExternalId, cancellationToken);
        var byCard = composed.Invoices
            .GroupBy(i => i.CardExternalId)
            .ToDictionary(g => g.Key, g => g.ToList());

        return cards.Select(card =>
        {
            // Regra CardLimit: soma apenas saldos positivos de faturas não pagas; crédito de uma fatura não reduz dívida de outra.
            var used = byCard.GetValueOrDefault(card.ExternalId)?
                .Where(inv => inv.Status != Contracts.InvoiceStatus.Paid && inv.RemainingBalance.Amount > 0)
                .Sum(inv => inv.RemainingBalance.Amount) ?? 0m;

            return new CardLimit(card.ExternalId, card.CreditLimit, new Money(used));
        }).ToArray();
    }

    public async Task<IReadOnlyList<ReadOnlyCashbackInvoice>> GetCashbackInvoicesAsync(
        ReferenceMonth fromMonth,
        ReferenceMonth toMonth,
        Guid? bankExternalId = null,
        Guid? cardExternalId = null,
        CancellationToken cancellationToken = default)
    {
        var composed = await GetInvoicesAsync(fromMonth, toMonth, cardExternalId, cancellationToken);
        var states = (await store.GetAsync(cancellationToken)).ToDictionary(x => (x.CardExternalId, x.Month));
        var receiptsByInvoiceId = (await store.GetCashbackReceiptsAsync(cancellationToken))
            .ToDictionary(r => r.InvoiceExternalId);

        var result = new List<ReadOnlyCashbackInvoice>();
        foreach (var inv in composed.Invoices)
        {
            if (bankExternalId is { } targetBank && inv.BankExternalId != targetBank)
            {
                continue;
            }

            var state = states.GetValueOrDefault((inv.CardExternalId, inv.Month));
            var receipt = state is not null ? receiptsByInvoiceId.GetValueOrDefault(state.ExternalId) : null;

            var purchasesBase = Math.Max(
                0m,
                -inv.Entries
                    .Where(e => !e.IsProjected && !e.Entry.IsInvoiceAdjustment)
                    .Sum(e => e.Entry.Amount.Amount));

            if (receipt is null && inv.ExpectedCashback.IsZero && purchasesBase == 0m)
            {
                continue;
            }

            CashbackStatus cbStatus;
            if (receipt is not null)
            {
                cbStatus = CashbackStatus.Received;
            }
            else if (inv.Status == Contracts.InvoiceStatus.Paid)
            {
                cbStatus = CashbackStatus.ToReceive;
            }
            else
            {
                cbStatus = CashbackStatus.Expected;
            }

            result.Add(new ReadOnlyCashbackInvoice(
                inv.CardExternalId,
                inv.CardName,
                inv.IsCardActive,
                inv.BankExternalId == Guid.Empty ? null : inv.BankExternalId,
                inv.BankExternalId == Guid.Empty ? null : inv.BankName,
                inv.Month,
                inv.Status,
                new Money(purchasesBase),
                inv.ExpectedCashback,
                cbStatus,
                receipt?.Received,
                receipt?.Expected,
                receipt is not null ? (Contracts.CashbackDestination)receipt.Destination : null,
                inv.CurrentCardCashbackPercent,
                inv.CashbackInWholeUnits));
        }

        return result;
    }
}
