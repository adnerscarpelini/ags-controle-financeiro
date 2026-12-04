# Fechamento do mês

Origem: [#168](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/168). Gerada pela
[rotina diária](due-items.md#rotina-diária) e exibida no [sino](notification-bell.md).

Reconhece o que deu certo no **mês anterior**, já completo. É rara de propósito: no máximo uma por mês, e só quando há o
que comemorar.

## Quando é gerada

- Na primeira execução da rotina no mês (normalmente no dia 1, às 03:00). Se a aplicação estava desligada no dia 1, sai
  no dia em que ela subir.
- Com uma notificação de fechamento já gravada no mês atual, não gera outra. Enquanto nenhuma regra se aplica, a rotina
  volta a avaliar nos dias seguintes.
- Na virada do ano, o dia 1º de janeiro fala de dezembro do ano anterior.

## Regras

| Regra | Cálculo | Frase |
| --- | --- | --- |
| Mês no positivo | Receitas **recebidas** menos despesas do mês anterior, pelo mês de referência, como no [resumo do mês](../reports/monthly-summary.md). Receitas pendentes não entram. | Parabéns! Novembro fechou no positivo: sobraram R$ 1.850,00. |
| Variável abaixo do normal | Gasto variável do mês anterior, pela data, abaixo da mediana dos 6 meses anteriores a ele em mais de 15% e de R$ 150,00. Mesma base das [dicas do dia](daily-tips.md): fixa, variável, mediana e mínimo de 3 meses de histórico. | Você gastou R$ 1.200,00 a menos que o normal no variável em novembro. Bom trabalho! |

- As despesas vêm de `IMonthlySummaries` (Reports) e as receitas recebidas de `IEntryCatalog.QueryAsync` (Transactions),
  ambas pelo mês de referência. Sem histórico suficiente, só a regra 1 vale.

## Notificação

- Tipo **Fechamento do mês**, nível **Positivo** (verde). Título "Novembro fechou bem"; link para Lançamentos.
- Traz as frases das regras que se aplicaram, com os valores como números (o "ocultar valores" funciona).
- Sem regra atendida, nada é criado. Mês no negativo não gera aviso neste tipo.
