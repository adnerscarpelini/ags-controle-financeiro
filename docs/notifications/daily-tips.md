# Dicas do dia

Origem: [#167](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/167). Gerada pela
[rotina diária](due-items.md#rotina-diária) e exibida no [sino](notification-bell.md).

Dicas de economia tiradas do histórico real por regras fixas, sem serviço externo nem modelo de linguagem. Os dados vão
**até ontem**.

## Base

- **Gasto:** toda despesa pela **data**, como no [comportamento do mês](../reports/monthly-behavior.md): a compra parcelada
  conta inteira na data da compra. Receitas, transferências, ajustes de saldo, pagamentos e ajustes de fatura não entram.
- **Fixa:** despesa de uma série recorrente ou de uma descrição que tenha série recorrente de despesa. **Variável** é o
  resto.
- **Normal:** a **mediana** dos 6 meses completos anteriores. Só contam os meses com alguma despesa, e são precisos pelo
  menos 3; com menos, nenhuma regra gera dica. A mediana não é puxada por um mês fora da curva.
- **Limite:** uma dica dispara quando a diferença passa de **15% e de R$ 150,00** ao mesmo tempo.

A leitura é feita pelos Contracts de Transactions (`IEntryCatalog.QueryAsync`, paginado, e
`IClassificationCatalog`), em `SpendingReader`. As regras são funções puras em `DailyTipRules`.

## Regras

| Regra | Quando | Texto |
| --- | --- | --- |
| Categoria acima do ritmo | A partir do dia 6. Gasto variável da categoria do dia 1 até ontem contra a mediana do mesmo intervalo. No máximo as 2 de maior excesso. | Reduza os gastos com Mercado: você já gastou R$ 1.240,00 este mês, R$ 380,00 acima do normal até o dia 12. |
| Ritmo do mês | A partir do dia 6. Gasto variável total do dia 1 até ontem contra a mediana do mesmo intervalo. | No ritmo atual, o mês fecha acima do normal. Para voltar ao normal, gaste até R$ 250,00 por dia no variável. |
| Conta fixa acima do normal | Ocorrência fixa efetivada ontem contra a mediana mensal da mesma descrição (em pelo menos 3 meses). | A conta CPFL Paulista deste mês veio R$ 520,00, R$ 160,00 acima do normal. Vale revisar o consumo. |

- **Folga por dia** = (mediana do mês inteiro − gasto até ontem) ÷ dias restantes, contando hoje. Se não sobra folga, o
  texto vira "Evite gastos variáveis nos próximos dias: o normal do mês já foi atingido.", sem valor negativo.
- **Efetivada ontem:** fora do cartão, com baixa ontem; no cartão, que não tem baixa, com data de compra ontem. Assim a
  conta é analisada uma única vez, na madrugada seguinte. Pendentes nunca entram. No dia 1, o normal da conta usa os 6
  meses anteriores ao mês de ontem.

## Notificação

- Tipo **Dicas do dia**, uma por dia, com todas as dicas que dispararam. Título "1 dica para economizar" ou "N dicas para
  economizar"; link para Lançamentos.
- Nível **Dica** (azul); sobe para **Alerta** quando o ritmo do mês passa de **30% e de R$ 300,00**.
- Os valores ficam como números no conteúdo, então "ocultar valores" funciona.
- Sem dica, nada é criado.
