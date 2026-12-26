# Galeria de telas

Prints da aplicação com **dados fictícios** do universo Star Wars: bancos, contas, cartões, pessoas
e lançamentos foram inventados só para a demonstração. Nenhum dado financeiro real aparece aqui.
Os nomes são usados apenas como texto, sem logos ou marcas oficiais.

As telas mostram o design system Material Design 3 do AGS Finanças, com o novo símbolo da marca, superfícies
tonais e destaque seletivo dos valores financeiros. As capturas foram feitas no tema escuro, em uma janela
de aproximadamente 1440 × 900, salvo quando indicado. Esta galeria nasceu da
[#135](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/135) e acompanha a reformulação visual
do aplicativo.

> **[Veja o MCP em ação →](../mcp/README.md)** Conheça as dez consultas financeiras e acompanhe a execução de cada uma no MCP Inspector.

## Conexões MCP

Em **Configurações → Conexões MCP**, o titular escolhe as consultas permitidas para cada assistente, define a validade e pode revogar o acesso.

[![Conexões MCP no tema escuro com três autorizações fictícias e conjuntos de permissões diferentes](../mcp/connections.png)](../mcp/README.md#permissoes)

## Dashboard

Faixa Hoje com o saldo das contas correntes, as faturas a pagar, as pendências dos próximos dias e as atrasadas
([#143](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/143)).

![Dashboard com a faixa Hoje: saldo nas contas correntes, faturas a pagar fechadas e abertas, próximos 7 dias e atrasados](dashboard.png)

Mais abaixo, a faixa Mês com seletor: receitas, gasto e a pagar no mês, despesas por categoria e receitas por origem.

![Faixa Mês do Dashboard com receitas, gasto e a pagar de novembro e as despesas por categoria comparadas ao mês anterior e à média](dashboard-month.png)

## Lançamentos

Receitas e despesas do mês, com situação (pago, pendente, atrasado ou cartão), categoria, conta ou cartão e totais.

![Lista de lançamentos de novembro com saldo atual, receitas, despesas, balanço mensal e um cashback recebido](transactions.png)

## Lançamentos com Agrupar cartões

Os itens de cada cartão viram uma linha por cartão e fatura, com a soma; os totais não mudam.

![Lançamentos com os cartões agrupados em uma linha por fatura](transactions-grouped.png)

## Lançamentos fixos

Receitas e despesas recorrentes, no cartão ou na conta, com o dia de cada mês.

![Lançamentos fixos com plano da HoloNet, soldo, aluguel do hangar e mensalidade do treinamento Jedi](recurring-entries.png)

## Contas

Saldo atual e previsto de cada conta, com os totais.

![Contas correntes, investimento e poupança com saldo atual e previsto](accounts.png)

## Cartões

Carteira de cartões com a fatura aberta, o vencimento, o limite disponível, o percentual de cashback e a fatura fechada a
pagar.

![Cartões com fatura aberta, cashback de 1,5% e 1%, limite disponível e aviso da fatura fechada](cards.png)

## Detalhe da fatura

Compras de uma fatura Fechada, com parcela, a coluna Cashback, o cashback previsto, fechamento, vencimento e saldo
restante ([#153](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/153)).

![Fatura fechada de dezembro com compras, parcela 3 de 4, cashback de 1% por compra e ações de reabrir, ajustar e pagar](invoice-detail.png)

## Cashback

Painel do cashback pelo mês da fatura: previsto, a receber e recebido, uma linha por cartão e o histórico do ano
([#153](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/153)).

![Painel de cashback de novembro com um cashback a receber, um recebido e o histórico recebido em 2026](cashback.png)

A ação Receber, disponível com a fatura Paga, confirma a data, o valor e o destino: conta corrente ou abatimento na
fatura Aberta.

![Janela Receber cashback com data, valor previsto e destino em conta corrente](cashback-receive.png)

## Planejamento

Orçamento do mês com metas por categoria, despesas pagas e previstas e o que resta ou excedeu.

![Planejamento de novembro com metas por categoria, uma categoria excedida e os totais do mês](planning.png)

## Relatórios: visão de 19 meses

Receitas, despesas e saldo por mês, abertos por categoria, com previstas em itálico.

![Visão de 19 meses com receitas, inclusive cashback, e despesas por categoria](reports-19-months.png)

## Reembolsos

Despesas divididas com outras pessoas, com o percentual, o valor a receber e a situação de cada uma.

![Reembolsos de todos os meses com um recebido de Han Solo e um pendente de Chewbacca](reimbursements.png)

## Nova despesa no cartão

Janela de lançamento com valor, data, descrição, categoria, cartão e a fatura em que a compra entra.

![Janela de nova despesa no cartão preenchida, com a fatura 01/2027 Aberta selecionada](new-expense.png)

## Configurações

Preferências do aplicativo, como tema e tela inicial.

![Configurações gerais com tema e tela inicial](settings.png)

## Sobre

Versão em execução, desenvolvedor e página do projeto.

![Janela Sobre com a versão da aplicação](about.png)

## No celular

Dashboard, Lançamentos e Cartões numa tela de celular (390 × 844), com a barra de navegação inferior e o botão Novo flutuante.

<p>
  <img src="dashboard-mobile.png" alt="Dashboard no celular" width="250">
  <img src="transactions-mobile.png" alt="Lançamentos no celular" width="250">
  <img src="cards-mobile.png" alt="Cartões no celular" width="250">
</p>

## Tema claro

O mesmo Dashboard com o tema claro, escolhido nas configurações.

![Dashboard no tema claro](dashboard-light.png)
