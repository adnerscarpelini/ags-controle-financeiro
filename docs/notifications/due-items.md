# Vencimentos e rotina diária

Origem: [#166](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/166). Exibição no
[sino](notification-bell.md).

## Rotina diária

- Serviço em segundo plano do host (`NotificationScheduler`), no padrão do backup agendado e do fechamento de faturas.
- Roda uma vez por dia no horário `Notifications:ScheduleTime` (variável `Notifications__ScheduleTime`, no Compose
  `AGS_NOTIFICATIONS_TIME`), padrão **03:00**, depois do backup das 02:00, no fuso de negócio (`TimeProvider`, `TZ`).
- Um horário inválido não impede a subida: vale 03:00 e um aviso vai ao log.
- Se a aplicação estava desligada no horário, roda assim que sobe, no mesmo dia. Antes do horário, espera.
- Durante a manutenção (restauração de backup) não roda; tenta no minuto seguinte.
- Cada gerador (`INotificationGenerator`) roda isolado na rotina (`INotificationRoutine`): a falha de um não impede os
  outros. O erro vai ao log e a `diagnostics.error_records`, sem dados financeiros, e a rotina tenta de novo em 1 hora.
- É idempotente: no máximo uma notificação de cada tipo por dia (índice único). Rodar de novo, ou reiniciar a aplicação,
  não cria outra nem atualiza a existente.

## Notificação "Vencimentos"

**Itens**, lidos só pelos Contracts, sem segunda regra de cálculo:

- despesas e transferências **pendentes** fora do cartão, pela data prevista: a mesma
  [agenda de pendências](../reports/pending-agenda.md) do Dashboard (`IPendingAgenda`). Receitas a receber ficam de fora;
- **faturas** com saldo a pagar: a mesma seleção do card [Faturas a pagar](../reports/invoices-dashboard.md)
  (`IInvoiceCatalog.GetPayableAsync`), com o saldo restante e o vencimento do cartão. Fatura Paga não entra.

**Grupos**, cada um com o total:

| Grupo | Data | Nível |
| --- | --- | --- |
| Vencidas | anterior a hoje | Crítico |
| Vencem hoje | hoje | Alerta |
| Vencem amanhã | amanhã (atravessa mês e ano) | Dica |

- A criticidade da notificação é a do grupo mais grave.
- Cada item mostra descrição, data, valor e conta. Fatura aparece como "Fatura <cartão>"; transferência, como
  "Transferência para <destino>", com "Sai de <origem>".
- Título com o resumo: "1 vencida", "2 vencendo hoje ou amanhã", "2 vencidas e 3 vencendo hoje ou amanhã".
- É a **foto do momento da geração**: mostra "Gerada em dd/MM/yyyy HH:mm" e o atalho "Ver pendências" (`/pendentes`).
  Pagar depois não altera a notificação.
- Sem nenhum item, não cria notificação.

Fora do escopo: receitas a receber, atualizar a notificação depois de gerada e pagar pela notificação.
