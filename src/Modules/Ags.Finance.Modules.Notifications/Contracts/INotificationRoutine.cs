namespace Ags.Finance.Modules.Notifications.Contracts;

/// <summary>
/// Rotina diária das notificações: roda cada gerador de forma isolada para o dia de hoje (fuso de negócio). É idempotente:
/// rodar de novo no mesmo dia não cria uma segunda notificação de nenhum tipo.
/// </summary>
public interface INotificationRoutine
{
    Task<NotificationRoutineResult> RunAsync(CancellationToken cancellationToken = default);
}

/// <param name="Date">Dia de referência da execução.</param>
/// <param name="Created">Tipos que geraram uma notificação nova.</param>
/// <param name="Failed">Tipos cujo gerador falhou; o erro foi registrado e os demais rodaram.</param>
public sealed record NotificationRoutineResult(DateOnly Date, IReadOnlyList<NotificationKind> Created, IReadOnlyList<NotificationKind> Failed);
