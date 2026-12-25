using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Invoices.Contracts;
using Ags.Finance.Modules.Invoices.Domain;
using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Invoices.Application;

internal static class InvoiceCalendar
{
    /// <summary>Situação pelo calendário do cartão: a gravada, se não for Aberta; senão Fechada a partir do corte, salvo reabertura que suprime o fechamento automático.</summary>
    public static Contracts.InvoiceStatus Status(ReferenceMonth candidate, Invoice? state, CreditCardDetails card, TimeProvider clock)
    {
        if (state is not null && state.Status != Domain.InvoiceStatus.Open) { return (Contracts.InvoiceStatus)state.Status; }
        var cutoff = InvoiceClosingDate.Cutoff(candidate, card.ClosingDay, card.DueDay, card.IncludesClosingDay, clock.LocalTimeZone);
        return state?.AutoCloseSuppressed != true && cutoff <= clock.GetUtcNow() ? Contracts.InvoiceStatus.Closed : Contracts.InvoiceStatus.Open;
    }

    /// <summary>Primeira fatura Aberta a partir de <paramref name="month"/>: a que recebe uma compra nova. Null quando o calendário suportado acaba.</summary>
    public static ReferenceMonth? FirstOpenMonth(ReferenceMonth month, IReadOnlyDictionary<ReferenceMonth, Invoice> states, CreditCardDetails card, TimeProvider clock)
    {
        var candidate = month;
        while (Status(candidate, states.GetValueOrDefault(candidate), card, clock) != Contracts.InvoiceStatus.Open)
        {
            if (candidate == new ReferenceMonth(9999, 12)) { return null; }
            candidate = candidate.AddMonths(1);
        }

        return candidate;
    }
}
