# Módulo de notificações

**Estado:** módulo e persistência (#164), [sino](../notifications/notification-bell.md) (#165) e
[vencimentos com a rotina diária](../notifications/due-items.md) (#166) e [dicas do dia](../notifications/daily-tips.md)
(#167) implementados. O fechamento do mês e a limpeza vêm nas issues
[#168](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/168) e
[#169](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/169).

## Contexto

O aplicativo mostra avisos gerados todos os dias (vencimentos, dicas, fechamento do mês) num sino no topo. Eles
precisam ser gravados para guardar o estado de leitura e o histórico curto. `Reports` é somente leitura e não tem
tabelas; `Diagnostics` e `Preferences` têm outra responsabilidade.

## Decisão

- Módulo `Ags.Finance.Modules.Notifications`, com schema `notifications`, `NotificationsDbContext` e histórico
  `notifications.__ef_migrations` próprios.
- Tabela `notifications.notifications`:

  | Coluna | Tipo | Uso |
  | --- | --- | --- |
  | `Id`, `ExternalId`, `CreatedAt`, `UpdatedAt` | padrão | colunas de toda entidade |
  | `Kind` | texto | tipo (`DueItems`, `DailyTips`, `MonthClosing`); tipo novo não muda a tabela |
  | `Severity` | texto | `Critical`, `Warning`, `Info` ou `Positive` |
  | `ReferenceDate` | `date` | dia a que a notificação se refere |
  | `Title` | texto (200) | título curto da lista |
  | `Content` | `jsonb` | conteúdo estruturado e versionado por tipo, com valores em centavos |
  | `ReadAt` | `timestamptz` nulo | quando foi lida |

- Índice único em (`Kind`, `ReferenceDate`): no máximo uma notificação de cada tipo por dia. O store consulta antes
  de gravar e, numa corrida, o índice decide; a segunda gravação volta `false`, sem exceção.
- O conteúdo **nunca é HTML**: a interface desenha o JSON com componentes, para seguir o tema, os tokens e o
  "ocultar valores", sem risco de injeção.
- Geração: o host roda `INotificationRoutine` uma vez por dia; a rotina chama cada `INotificationGenerator` isolado. Os
  geradores leem os Contracts de outros módulos e devolvem a notificação do dia ou nada.
- Dependências: Notifications consome somente Contracts de Accounts, Transactions, Invoices e Reports, sem SQL entre
  schemas. Nenhum módulo depende dele; só o host Web o usa.

## Alternativas

- **Gravar em Reports:** contraria a decisão de manter Reports somente leitura.
- **Gravar HTML pronto:** mais simples de exibir, mas ignoraria tema, "ocultar valores" e abriria espaço para injeção.
- **Uma tabela por tipo:** mais rígida; o JSON versionado permite tipos novos sem migration.

## Consequências

- O host registra e migra o módulo na subida e na restauração de backup (`backup restore`).
- O backup cobre o schema como os demais, sem configuração extra.
