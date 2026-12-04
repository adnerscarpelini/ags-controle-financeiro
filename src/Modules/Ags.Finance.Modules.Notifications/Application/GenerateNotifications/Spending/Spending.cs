namespace Ags.Finance.Modules.Notifications.Application.GenerateNotifications.Spending;

/// <summary>
/// Uma despesa pela data dela, como no comportamento do mês (#117): compra no cartão na data da compra e cada parcela com a
/// data da compra, então a parcelada conta inteira no dia em que foi feita. <see cref="Amount"/> é positivo.
/// </summary>
/// <param name="IsFixed">De uma série recorrente ou de uma descrição que tenha série recorrente.</param>
/// <param name="EffectiveDate">Dia da baixa, fora do cartão; nulo enquanto pendente e no cartão, que não tem baixa.</param>
internal sealed record Spending(
    DateOnly Date,
    decimal Amount,
    Guid CategoryId,
    string CategoryName,
    Guid MerchantId,
    string MerchantName,
    bool IsFixed,
    bool IsCard,
    DateOnly? EffectiveDate);

/// <summary>Lê as despesas de um intervalo de datas pelos Contracts de Transactions.</summary>
internal interface ISpendingReader
{
    Task<IReadOnlyList<Spending>> ReadAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
}
