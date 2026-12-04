namespace Ags.Finance.Modules.Notifications.Contracts;

/// <summary>
/// Rotina diária das notificações: exclui as que passaram da retenção (<see cref="NotificationRetention"/>) e roda cada gerador
/// de forma isolada para o dia de hoje (fuso de negócio). É idempotente: rodar de novo no mesmo dia não cria uma segunda
/// notificação de nenhum tipo.
/// </summary>
public interface INotificationRoutine
{
    Task<NotificationRoutineResult> RunAsync(CancellationToken cancellationToken = default);
}

/// <param name="Date">Dia de referência da execução.</param>
/// <param name="Created">Tipos que geraram uma notificação nova.</param>
/// <param name="Failed">Tipos cujo gerador falhou; o erro foi registrado e os demais rodaram.</param>
/// <param name="Removed">Notificações excluídas pela retenção.</param>
/// <param name="CleanupFailed">A limpeza falhou; o erro foi registrado e a geração rodou mesmo assim.</param>
public sealed record NotificationRoutineResult(DateOnly Date, IReadOnlyList<NotificationKind> Created, IReadOnlyList<NotificationKind> Failed, int Removed = 0, bool CleanupFailed = false)
{
    /// <summary>Limpeza e todos os geradores rodaram sem erro.</summary>
    public bool Succeeded => Failed.Count == 0 && !CleanupFailed;
}
