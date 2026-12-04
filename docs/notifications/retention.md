# Retenção de 30 dias

Origem: [#169](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/169).

As notificações valem por pouco tempo, então ficam guardadas por no máximo **30 dias**.

- A [rotina diária](due-items.md#rotina-diária) começa excluindo as notificações com data de referência anterior a
  **hoje − 30 dias**, lidas ou não (`NotificationRetention.OldestKept`). A de exatamente 30 dias atrás fica e sai na
  execução seguinte.
- A limpeza roda em toda execução da rotina, inclusive quando nada novo é gerado e na recuperação ao subir depois do
  horário.
- Exclusão definitiva, sem lixeira. O backup diário continua cobrindo o banco.
- O [sino](notification-bell.md) já mostra só os últimos 30 dias, então uma não lida excluída deixa de contar.
- Uma falha na limpeza vai ao log e a `diagnostics.error_records`, sem dados financeiros. A geração do dia continua, e a
  rotina tenta de novo em 1 hora, como na falha de um gerador.
