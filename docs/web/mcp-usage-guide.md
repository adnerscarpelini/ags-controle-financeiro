# Guia de uso e roteiro de decisões MCP (#208)

Este guia mapeia as 7 perguntas financeiras principais e as conferências de extrato às ferramentas MCP de leitura, suas permissões mínimas e exemplos fictícios reproduzíveis. Todas as consultas são somente leitura e nunca gravam ocorrências, faturas ou simulações.

## Mapeamento das 7 decisões

| # | Pergunta | Ferramentas | Base temporal | Permissões mínimas |
| --- | --- | --- | --- | --- |
| 1 | **Onde os gastos aumentaram este mês?** | `totais_por_categoria` (`comparePreviousMonths`) + `lancamentos` | `purchase_date` | `totais_por_categoria` (+ `lancamentos` para itens) |
| 2 | **Quanto de uma renda extra posso separar hoje?** | `saldos` + `extrato_caixa` + `projetar_caixa` | `cash_cutoff` / `cash_projection` | `saldos`, `extrato_caixa`, `projetar_caixa` |
| 3 | **Como atingir uma meta com valor já guardado e prazo?** | `saldos` + `projetar_caixa` (`reservedInBalanceCents`, `floorCents`) | `cash_projection` | `saldos`, `projetar_caixa` |
| 4 | **Quanto da fatura posso adiantar hoje sem apertar as próximas semanas?** | `faturas` + `projetar_caixa` (`invoicePrepaymentCents`, `invoicePrepaymentDueDate`) | `invoice_reference` / `cash_projection` | `faturas`, `projetar_caixa` |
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
Ordena categorias pela diferença absoluta em reais frente à média do mesmo trecho (dias 1 a 15) dos dois meses anteriores.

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

### 3. Comparação de antecipação de fatura (`projetar_caixa`)
Compare duas chamadas transitórias: uma com `invoicePrepaymentCents = 0` e outra com `invoicePrepaymentCents = 50000` e `invoicePrepaymentDueDate = "2026-06-05"`. A antecipação reduz o caixa hoje em R$ 500,00 e abate R$ 500,00 no vencimento, mantendo a curva igual após a quitação.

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
