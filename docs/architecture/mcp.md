# Arquitetura MCP de leitura (#180)

**Estado:** decisão aprovada e em implementação nos lotes 11, 12 e 13 (#180–#214).

## Contexto

O `Ags.Finance.Web` é um host único com sessão de navegador (cookie) e contratos de módulos que misturam consultas e comandos. Para permitir que agentes externos (como Codex CLI, Gemini CLI e clientes MCP de terminal) respondam perguntas de análise e planejamento financeiro sem acesso ao banco nem escrita financeira, é necessário definir uma fronteira de protocolo, autenticação, autorização por ferramenta e isolamento de leitura.

## Decisão

1. **Adaptador no host Web (`Ags.Finance.Web/Mcp`):** o endpoint `/mcp` é hospedado no próprio `Ags.Finance.Web` usando o SDK oficial C# para ASP.NET Core (`ModelContextProtocol.AspNetCore`) com transporte **Streamable HTTP** sobre **HTTPS** em rede privada ou VPN.
2. **Autenticação própria por conexão (`McpBearer`):** cada cliente recebe uma credencial Bearer opaca individual administrada pelo proprietário. O esquema `McpBearer` é separado da sessão de navegador (cookie):
   - `/mcp` aceita apenas Bearer MCP (nunca cookie de sessão) e nunca redireciona para `/login`;
   - credenciais MCP nunca acessam páginas Blazor, configurações nem endpoints de escrita/administração;
   - trata-se de autenticação própria do AGS para rede privada, sem descoberta OAuth automática.
3. **Concessões no `Identity`:** o módulo `Identity` persiste as conexões MCP (identificador externo, rótulo administrativo, verificador irreversível do segredo, validade UTC obrigatória, versão, estado, permissões explícitas, vínculo com `User.SecurityStamp` e geração de instalação) e o estado global (desativado por padrão).
4. **Somente leitura e isolamento de banco:**
   - ferramentas MCP consomem apenas contratos de leitura dos módulos financeiros (`Accounts`, `Transactions`, `Invoices`, `Reimbursements`, `Reports`) e nunca `Infrastructure` nem contratos com comandos/escrita;
   - nenhuma ferramenta MCP tem acesso a `Attachments`, `Notifications`, `Diagnostics`, `Imports` ou preferências administrativas;
   - consultas financeiras do MCP executam em conexão PostgreSQL dedicada com papel de privilégios mínimos (`SELECT` apenas nos schemas financeiros) e transação `READ ONLY`, sem fallback para a conexão gravável;
   - projeções de recorrências, transferências e faturas são calculadas em memória sem persistir ocorrências nem fechar faturas.
5. **Negação por padrão:** toda ferramenta nova nasce desmarcada em todas as conexões existentes e precisa declarar explicitamente sua permissão no catálogo. A ativação global é opcional e começa desligada.
6. **Manutenção e restauração de backup:** o endpoint `/mcp` respeita o modo de manutenção exclusiva (503 JSON, sem HTML nem detalhes do backup) e toda restauração de backup desativa o MCP e gira a geração de instalação, invalidando credenciais anteriores.

## Matriz de ferramentas, permissões e dependências

| Ferramenta | Permissão | Área | Escopo / resumo | Módulos consultados (somente leitura) |
| --- | --- | --- | --- | --- |
| `consultar_extrato` | `consultar_extrato` | Extrato e gastos | Lista paginada de receitas e despesas por período com filtro de fixos, tipo, forma, conta/cartão e categoria (#189) | Accounts, Transactions, Invoices |
| `resumir_periodo` | `resumir_periodo` | Extrato e gastos | Totais de receitas, despesas e resultado do intervalo completo, separando registrado e projetado (#190) | Transactions, Reports |
| `agrupar_por_categoria` | `agrupar_por_categoria` | Extrato e gastos | Agrupamento de receitas e despesas por categoria e subcategoria na mesma base do extrato (#191) | Transactions, Reports |
| `consultar_saldos_contas` | `consultar_saldos_contas` | Caixa e planejamento | Saldo efetivo por conta na data de corte, com instituição e status (#209) | Accounts, Transactions |
| `consultar_extrato_caixa` | `consultar_extrato_caixa` | Caixa e planejamento | Fluxo de caixa efetivado e previsto por conta, incluindo débitos de fatura e transferências recorrentes (#200) | Accounts, Transactions, Invoices |
| `projetar_margem_diaria` | `projetar_margem_diaria` | Caixa e planejamento | Curva diária de saldo, dia de menor folga e margem segura para reservas ou novas despesas (#212) | Accounts, Transactions, Invoices, Reports |
| `consultar_faturas` | `consultar_faturas` | Cartões | Faturas por cartão com fechamento, vencimento, situação, valor em aberto e compromissos futuros (#210) | Accounts, Transactions, Invoices |
| `consultar_limite_cartoes` | `consultar_limite_cartoes` | Cartões | Limite total, comprometido (faturas + parcelas futuras) e limite disponível por cartão (#211) | Accounts, Transactions, Invoices |
| `consultar_compartilhamento` | `consultar_compartilhamento` | Compartilhamento | Gastos compartilhados e reembolsos por pessoa e fatura, distinguindo pendente e recebido (#213) | Accounts, Transactions, Invoices, Reimbursements |
| `comparar_cashback` | `comparar_cashback` | Cartões | Cashback previsto, a receber e recebido confirmado por cartão e banco, com taxa efetiva e cobertura (#214) | Accounts, Transactions, Invoices |

### Convenções de resposta e limites (#186)

- Valores monetários em BRL como inteiros em **centavos** (`long`), com sinal documentado por ferramenta. Nunca ponto flutuante.
- Datas em ISO-8601 (`YYYY-MM-DD`), meses em `YYYY-MM`, fuso explícito (`America/Sao_Paulo`), data de corte (`cutoffDate`), base temporal (`temporalBasis`) e estado de projeção (`projectionStatus`).
- Paginação estável com cursor assinado vinculado à conexão, versão de permissões e filtros normalizados: padrão 50 itens, máximo 200.
- Janela máxima de 12 meses por chamada para listas por intervalo (permitindo janelas sucessivas), 30 requisições/minuto por conexão, timeout de 15 s e teto de 1 MiB por resposta (configuráveis).

## Semântica temporal: compra parcelada no cartão vs. pagamento de fatura

Considere uma compra fictícia de **R$ 300,00 em 3 parcelas de R$ 100,00** feita em **2026-03-20** num cartão que fecha dia 25 e vence dia 05 do mês seguinte, cujo pagamento da fatura de abril ocorre na conta corrente em **2026-04-05**:

| Visão / Ferramenta | Base temporal | Como contabiliza a compra | Como trata o pagamento da fatura (2026-04-05) |
| --- | --- | --- | --- |
| Comportamento / gasto por data da compra (`consultar_extrato` com base de compra, `resumir_periodo`, `agrupar_por_categoria`) | `purchase_date` (`2026-03-20`) | Soma os **R$ 300,00** (ou as 3 parcelas agrupadas na data de compra) em março/2026 | **Ignora** como despesa (`InvoicePayment` nunca é despesa; evita dupla contagem) |
| Orçamento / competência de fatura (`consultar_extrato` com base de referência, `consultar_faturas`) | `invoice_reference` (`2026-04`, `2026-05`, `2026-06`) | Soma **R$ 100,00** em cada uma das três faturas | Abate apenas o valor em aberto da fatura `2026-04`; não cria nova despesa |
| Caixa da conta corrente (`consultar_extrato_caixa`, `consultar_saldos_contas`, `projetar_margem_diaria`) | `cash_date` (`2026-04-05`) | **Não debita** a compra individual na conta corrente | Debita o `InvoicePayment` (ou obrigação prevista da fatura) da conta na data do pagamento/vencimento |

Dessa forma, nenhuma visão duplica a despesa e toda consulta informa explicitamente sua `temporalBasis`.

## Alternativas consideradas

- **Serviço separado ou executor SQL:** descartado; duplica regras de domínio (fechamento de fatura, parcelas, cashback, reembolsos) e expõe o esquema relacional.
- **Reaproveitar cookie de sessão ou credencial do banco:** descartado; viola isolamento de privilégios e impede revogação individual por cliente.
- **Permitir contratos de catálogo diretamente no adaptador MCP:** descartado; contratos existentes combinam leitura e escrita, exigindo separação explícita para os adaptadores MCP.

## Consequências

- Os testes de arquitetura (`McpArchitectureTests`) impedem acesso de `Ags.Finance.Web.Mcp` à `Infrastructure` dos módulos, referências do domínio ao SDK MCP e injeção de contratos de escrita nos adaptadores de ferramentas.
- Toda nova ferramenta exige entrada explícita na matriz de permissões e nasce desabilitada em conexões existentes.
