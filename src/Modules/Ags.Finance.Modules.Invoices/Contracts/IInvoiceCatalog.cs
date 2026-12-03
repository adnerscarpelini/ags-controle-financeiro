using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Invoices.Contracts;

public sealed record InvoiceDetails(Guid CardExternalId, string CardName, ReferenceMonth Month, Money Total, IReadOnlyList<EntryDetails> Entries, InvoiceStatus Status = InvoiceStatus.Open, Guid? ExternalId = null, IReadOnlyList<InvoicePaymentDetails>? Payments = null, bool HasConfirmedPayment = false, DateTimeOffset? PaidAt = null, IReadOnlyList<EntryDetails>? Forecast = null, bool ForecastIncluded = false, bool CashbackInWholeUnits = false)
{
    public IReadOnlyList<InvoicePaymentDetails> PaymentHistory => Payments ?? [];
    public Money PaymentsTotal => new(PaymentHistory.Where(x => x.Kind == InvoicePaymentKind.Payment && x.UndoneAt is null).Sum(x => x.Amount.Amount));
    public Money CashbackTotal => new(PaymentHistory.Where(x => x.Kind == InvoicePaymentKind.Cashback).Sum(x => x.Amount.Amount));
    public Money DiscountsTotal => new(PaymentHistory.Where(x => x.Kind == InvoicePaymentKind.Discount).Sum(x => x.Amount.Amount));
    public Money RemainingBalance => Total - PaymentsTotal - CashbackTotal - DiscountsTotal;

    /// <summary>
    /// Cashback previsto: soma do previsto de cada compra pelo percentual gravado nela. Ajustes de fatura não geram cashback; nunca negativo.
    /// Com <see cref="CashbackInWholeUnits"/> (o banco paga em reais inteiros), a soma é arredondada para baixo; cada compra mantém os centavos.
    /// </summary>
    public Money ExpectedCashback
    {
        get
        {
            var total = Math.Max(0, Entries.Where(x => !x.IsInvoiceAdjustment).Sum(x => x.ExpectedCashback.Amount));
            return new(CashbackInWholeUnits ? Math.Floor(total) : total);
        }
    }

    /// <summary>
    /// Ocorrências recorrentes do cartão com data posterior a hoje numa fatura Aberta (subconjunto de <see cref="Entries"/>).
    /// Fatura Fechada ou Paga nunca tem previstas: o total inclui todas as ocorrências.
    /// </summary>
    public IReadOnlyList<EntryDetails> ForecastEntries => Forecast ?? [];

    /// <summary>Soma das previstas, como valor positivo de fatura.</summary>
    public Money ForecastTotal => new(-ForecastEntries.Sum(x => x.Amount.Amount));

    /// <summary>Total com as previstas, venham elas somadas (<c>ForecastIncluded</c>) ou à parte.</summary>
    public Money ProjectedTotal => ForecastIncluded ? Total : Total + ForecastTotal;

    /// <summary>Total já lançado até hoje, sem as previstas: é o que o banco mostra e o que o ajuste de total compara.</summary>
    public Money LaunchedTotal => ForecastIncluded ? Total - ForecastTotal : Total;

    /// <summary>Fatura cuja única movimentação são previstas deixadas fora do total (não conta como mês na média do ano).</summary>
    public bool OnlyForecast => !ForecastIncluded && ForecastEntries.Count > 0 && ForecastEntries.Count == Entries.Count;
}

public sealed record InvoiceDates(DateOnly ClosingDate, DateOnly DueDate);

/// <summary>Limite usado: saldo restante das faturas ainda não pagas do cartão, inclusive parcelas futuras. Crédito de uma fatura não reduz outra.</summary>
public sealed record CardLimit(Guid CardExternalId, Money Limit, Money Used)
{
    public Money Available => Limit - Used;

    public int UsedPercent => Limit.Amount <= 0 ? 0 : (int)Math.Min(100, Math.Round(Used.Amount / Limit.Amount * 100, MidpointRounding.AwayFromZero));
}

public sealed record SelectableInvoice(ReferenceMonth Month, InvoiceStatus Status);
public sealed record InvoiceSelection(ReferenceMonth? CalculatedMonth, ReferenceMonth? SuggestedMonth, IReadOnlyList<SelectableInvoice> Invoices, string? Error = null);

public interface IInvoiceCatalog
{
    Task<InvoiceSelection> GetSelectableInvoicesAsync(Guid cardExternalId, DateOnly date, ReferenceMonth? through = null, CancellationToken cancellationToken = default);
    Task<InvoiceObligations> GetObligationsAsync(ReferenceMonth selectedMonth, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InvoiceDetails>> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Datas de fechamento e vencimento da fatura, pelo calendário atual do cartão. Cartão inexistente devolve null.</summary>
    Task<InvoiceDates?> GetDatesAsync(Guid cardExternalId, ReferenceMonth month, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CardLimit>> GetCardLimitsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InvoiceDetails>> GetMonthAsync(ReferenceMonth month, CancellationToken cancellationToken = default);

    /// <summary>
    /// Faturas que ainda pedem pagamento hoje: Fechadas com saldo a pagar e, de cada cartão, a Aberta atual (a que recebe uma compra feita hoje)
    /// ou anterior a ela, desde que tenha gasto ou abatimento. Faturas Pagas e Abertas futuras ficam de fora. Ordenadas pelo vencimento.
    /// </summary>
    Task<IReadOnlyList<InvoiceDetails>> GetPayableAsync(CancellationToken cancellationToken = default);
}
