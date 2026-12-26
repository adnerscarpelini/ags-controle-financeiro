# Guia de uso e roteiro de decisões MCP (#208)

Este guia mapeia as 7 perguntas financeiras principais e as conferências de extrato às ferramentas MCP de leitura, suas permissões mínimas e exemplos fictícios reproduzíveis. Todas as consultas são somente leitura e nunca gravam ocorrências, faturas ou simulações.

## Mapeamento das 7 decisões

| # | Pergunta | Ferramentas | Base temporal | Permissões mínimas |
| --- | --- | --- | --- | --- |
| 1 | **Onde os gastos aumentaram este mês?** | `totais_por_categoria` (`comparePreviousMonths`) + `lancamentos` | `purchase_date` | `totais_por_categoria` (+ `lancamentos` para itens) |
| 2 | **Quanto de uma renda extra posso separar hoje?** | `saldos` + `extrato_caixa` + `projetar_caixa` | `cash_cutoff` / `cash_projection` | `saldos`, `extrato_caixa`, `projetar_caixa` |
| 3 | **Como atingir uma meta com valor já guardado e prazo?** | `saldos` + `projetar_caixa` (`reservedInBalanceCents`, `floorCents`) | `cash_projection` | `saldos`, `projetar_caixa` |
| 4 | **Quanto da fatura posso adiantar hoje sem apertar as próximas semanas?** | `faturas` + `projetar_caixa` (`invoicePrepaymentCents`, `invoicePrepaymentDueDate`, `invoicePrepaymentCardId`) | `invoice_reference` / `cash_projection` | `faturas`, `projetar_caixa` |
| 5 | **Qual é o teto de fatura que cabe neste ciclo?** | `faturas` (`hypotheticalPurchaseDate`) + `limites_cartao` + `projetar_caixa` | `invoice_reference` / `card_limit_position` / `cash_projection` | `faturas`, `limites_cartao`, `projetar_caixa` |
| 6 | **Quanto o grupo familiar pode gastar a mais no cartão neste mês?** | `gastos_compartilhados` + `limites_cartao` + `projetar_caixa` | `invoice_reference` | `gastos_compartilhados`, `limites_cartao`, `projetar_caixa` |
| 7 | **Qual banco deu mais cashback no período?** | `comparar_cashback` | `invoice_reference` | `comparar_cashback` |

## Exemplos fictícios de parâmetros e interpretação

### 1. Aumento de gastos por categoria até o dia de corte
```json
{
  "temporalBasis": "purchase_date",
  "fromDate": "2026-05-01",
  "toDate": "2026-05-15",
  "kind": "expense",
  "comparePreviousMonths": 2
}
```
A comparação usa os dias 1 a 15 de cada um dos dois meses anteriores. Se uma categoria teve R$ 100,00 no mês mais antigo e nenhum gasto no mais recente, `previousValuesCents` traz `[0, 10000]` e `previousAverageCents` vale `5000` (R$ 50,00).

### 2. Meta de reserva com piso de segurança (`projetar_caixa`)
```json
{
  "horizonDate": "2026-06-30",
  "floorCents": 30000,
  "reservedInBalanceCents": 0,
  "plannedContributionCents": 90000
}
```
Se uma reserva já está separada em outra conta fora do saldo consultado, mantenha `reservedInBalanceCents = 0` para não descontá-la duas vezes. `safeAdditionalTodayCents` informa quanto cabe aportar hoje sem romper `floorCents` em nenhum dia até `horizonDate`.

Por padrão, `includeUncertainInflows` é `false`. Uma receita pendente ou projetada só entra na comparação se você passar `true`. Nesse cenário, `marginDependsOnUncertainInflows` indica que a margem depende do recebimento. O saldo inicial já inclui as baixas efetivadas até hoje. A projeção considera as baixas futuras na data efetiva e traz as obrigações vencidas para hoje. Se a projeção estiver incompleta, `projectionGap` sinaliza a lacuna e `safeAdditionalTodayCents` fica sem valor.

### 3. Comparação de antecipação de fatura (`projetar_caixa`)
Simule primeiro sem antecipação. Repita a consulta com `invoicePrepaymentCents = 50000` e `invoicePrepaymentDueDate` igual à data de vencimento retornada por `faturas`. O vencimento deve ficar entre hoje e `horizonDate`. Se duas faturas vencerem no mesmo dia, use o `cardId` de `faturas` em `invoicePrepaymentCardId`. O valor deve caber no saldo projetado da fatura em aberto na conta consultada.

Com R$ 4.400,00 em conta e uma fatura de R$ 2.000,00, antecipar R$ 500,00 deixa R$ 3.900,00 hoje e R$ 1.500,00 a pagar no vencimento. Sem outros movimentos, o menor saldo e o saldo final são R$ 2.400,00.

Em `faturas`, a compra hipotética aponta para a primeira fatura aberta a partir do ciclo da compra. O cálculo respeita o dia de fechamento, o fechamento antecipado e a reabertura. O saldo atual e o limite usado seguem a preferência de somar recorrências antecipadamente ou na data. O saldo projetado inclui cada previsão uma única vez.

### 4. Comparação de cashback por banco (`comparar_cashback`)
```json
{
  "fromMonth": "2026-01",
  "toMonth": "2026-06"
}
```
Retorna `leaderByAmount` (maior valor confirmado em reais) e `leaderByEffectiveRate` (maior taxa ponderada = recebido confirmado / compras confirmadas na mesma base), distinguindo estimativas (`toReceiveEstimateCents`, `expectedEstimateCents`) de dinheiro efetivamente recebido.

## Conferências de extrato e regras conservadoras

- **Janelas maiores que 12 meses:** divida em janelas sucessivas de até 12 meses (sem sobreposição); o cursor de paginação é vinculado à conexão, versão de permissão e filtros.
- **Reembolsos pendentes:** nunca ampliam o teto de gasto nem o caixa disponível na simulação.
- **Lacunas de informação:** quando faltar piso, conta de reserva segregada, teto combinado do grupo ou permissão, o consultor deve explicitar a premissa e solicitar apenas o dado faltante.
