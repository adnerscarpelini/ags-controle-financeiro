# MCP no AGS Finanças

![Quanto posso guardar hoje? Com R$ 7.000 em conta, o aluguel e a fatura reduzem o saldo a R$ 2.350. Preservando R$ 500, a margem é de R$ 1.850.](cover.png)

**[Ver as 10 ferramentas](#catalogo)** · [Testar no Inspector](#inspector) · [Escolher permissões](#permissoes) · [Conectar um cliente](#conectar)

Com o **Model Context Protocol (MCP)**, você pode pedir ao assistente que analise suas finanças em português. O assistente identifica as consultas que você autorizou no AGS, escolhe os filtros e explica os resultados.

Você encontra suporte a MCP no [Codex CLI](https://developers.openai.com/codex/mcp/), no [Gemini CLI](https://geminicli.com/docs/tools/mcp-server/) e no [Claude Code](https://code.claude.com/docs/en/mcp). No AGS, cada conexão tem prazo e permissões próprias. **As dez ferramentas são de leitura.**

## Do saldo à decisão

> Tenho R$ 7.000 na conta e já guardei R$ 2.000 em outra conta para uma meta de R$ 6.000. Quanto posso separar hoje se quiser manter R$ 500 disponíveis até 9 de janeiro?

**Resposta possível do assistente**

Você pode guardar **R$ 1.850** neste cenário. Com os R$ 2.000 que já separou, a reserva chega a **R$ 3.850**. Faltam **R$ 2.150** para a meta. O dia mais apertado é 5 de janeiro, quando vence a fatura.

| Consulta | O que o AGS encontrou | Saldo |
| --- | --- | ---: |
| `saldos` | Dinheiro em conta em 26/12 | R$ 7.000 |
| `extrato_caixa` | Aluguel de R$ 650 em 27/12 | R$ 6.350 |
| `faturas` | Fatura de R$ 4.000 em 05/01 | R$ 2.350 |
| `projetar_caixa` | Depois de separar R$ 1.850 hoje, o saldo no dia mais apertado fica no piso escolhido. | **R$ 500** |

A projeção já desconta o aluguel e a fatura. Os R$ 2.000 da outra conta e a meta de R$ 6.000 vieram da pergunta. O assistente faz a conta e você decide se quer transferir o dinheiro.

<a name="inspector"></a>

## A consulta no MCP Inspector

Estas capturas mostram o [MCP Inspector oficial](https://modelcontextprotocol.io/docs/tools/inspector) conectado ao AGS de teste. À esquerda ficam as ferramentas autorizadas. O painel central mostra os parâmetros da chamada e o da direita exibe a resposta da API.

[![O Inspector lista dez ferramentas e executa projetar_caixa com piso de R$ 500 até 9 de janeiro.](inspector-cash.png)](inspector-cash.png)

**Entrada.** O agente envia a data final da simulação e o piso em centavos. `floorCents: 50000` significa R$ 500,00.

![Formulário de projeção de caixa preenchido no Inspector com horizonte e piso](inspector-input.png)

**Resposta.** O trecho abaixo mostra o menor saldo em `lowestBalanceCents` e a margem em `safeAdditionalTodayCents`. O valor `185000` equivale a **R$ 1.850,00**.

![Trecho da resposta do Inspector com saldo inicial de 700000, mínimo de 235000, piso de 50000 e margem de 185000 centavos](inspector-output.png)

Por padrão, a projeção exclui receitas pendentes e previstas. Use `includeUncertainInflows: true` para ver como a margem mudaria se elas chegassem. Se a projeção estiver incompleta, o AGS omite o valor de `safeAdditionalTodayCents` e sinaliza que faltam dados.

> **Quanto da fatura posso antecipar hoje?** Consulte `faturas` e teste um valor em `projetar_caixa`. Informe `invoicePrepaymentCents` em centavos e `invoicePrepaymentDueDate` com o vencimento. Se duas faturas vencerem no mesmo dia, indique o cartão em `invoicePrepaymentCardId`. A simulação desconta o valor hoje e abate a mesma quantia no vencimento.

<a name="catalogo"></a>

## As 10 ferramentas

Escolha uma pergunta para ver a chamada, o resultado e a captura correspondente. Todos os exemplos foram executados com dados fictícios em **26/12/2026**. Os valores monetários vêm em **centavos de real**. As datas usam `AAAA-MM-DD` e os meses de referência usam `AAAA-MM`.

| Caixa e planejamento | Receitas e despesas | Cartões e família |
| --- | --- | --- |
| [Saldos](#saldos) | [Resumo do período](#resumo_periodo) | [Faturas](#faturas) |
| [Extrato de caixa](#extrato_caixa) | [Totais por categoria](#totais_por_categoria) | [Limites](#limites_cartao) |
| [Projeção de caixa](#projetar_caixa) | [Lançamentos fixos e avulsos](#lancamentos) | [Gastos compartilhados](#gastos_compartilhados) |
| | | [Cashback](#comparar_cashback) |

No Inspector, cole o conteúdo de `arguments` em **Edit as JSON**. Para chamar pelo protocolo, use o bloco completo em uma sessão já inicializada. O AGS entrega o resultado em `result.content[0].text`, um texto JSON com os dados em `data`.

<a name="saldos"></a>

### Quanto tenho em conta agora?

`saldos` · Consulta o saldo efetivo de cada conta na data de corte. Se você omitir a data, o AGS usa o saldo de hoje.

Com R$ 600 de saldo anterior e R$ 6.400 recebidos, o saldo efetivo é **R$ 7.000**. O limite do cartão fica separado.

<details>
<summary>Ver chamada e captura de <code>saldos</code></summary>

```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "method": "tools/call",
  "params": {
    "name": "saldos",
    "arguments": {}
  }
}
```

[![MCP Inspector com os argumentos e o resultado de saldos no AGS de demonstração](inspector-balances.png)](inspector-balances.png)

</details>

<a name="extrato_caixa"></a>

### Que despesas ainda vão sair da conta?

`extrato_caixa` · Mostra o fluxo de caixa por data, incluindo transferências, ajustes, pagamentos e faturas a vencer.

O aluguel de **R$ 650** e a fatura de **R$ 4.000** somam **R$ 4.650** em saídas. As compras do cartão já estão dentro da fatura.

<details>
<summary>Ver chamada e captura de <code>extrato_caixa</code></summary>

```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "method": "tools/call",
  "params": {
    "name": "extrato_caixa",
    "arguments": {
      "fromDate": "2026-12-26",
      "toDate": "2027-01-09"
    }
  }
}
```

[![MCP Inspector com os argumentos e o resultado de extrato_caixa no AGS de demonstração](inspector-statement.png)](inspector-statement.png)

</details>

<a name="projetar_caixa"></a>

### Quanto posso guardar hoje?

`projetar_caixa` · Simula o saldo dia a dia a partir de hoje. Permite testar uma reserva, um aporte, uma despesa ou uma antecipação de fatura.

Com um piso de **R$ 500**, a margem é **R$ 1.850** até 09/01/2027. O saldo mínimo ocorre em 05/01. Para testar em outra data, escolha um horizonte de hoje em diante.

<details>
<summary>Ver chamada e captura de <code>projetar_caixa</code></summary>

```json
{
  "jsonrpc": "2.0",
  "id": 3,
  "method": "tools/call",
  "params": {
    "name": "projetar_caixa",
    "arguments": {
      "horizonDate": "2027-01-09",
      "floorCents": 50000
    }
  }
}
```

[![MCP Inspector com os argumentos e o resultado de projetar_caixa no AGS de demonstração](inspector-cash.png)](inspector-cash.png)

</details>

<a name="resumo_periodo"></a>

### Quanto ganhei e quanto gastei no período?

`resumo_periodo` · Soma receitas, despesas e resultado do período inteiro. Separa os valores registrados das previsões.

Entre 24/12 e 27/12, o AGS registrou **R$ 6.400** de receitas e **R$ 4.650** de despesas. O resultado do período foi **R$ 1.750**. O saldo da conta também inclui os R$ 600 que já estavam lá.

<details>
<summary>Ver chamada e captura de <code>resumo_periodo</code></summary>

```json
{
  "jsonrpc": "2.0",
  "id": 4,
  "method": "tools/call",
  "params": {
    "name": "resumo_periodo",
    "arguments": {
      "fromDate": "2026-12-24",
      "toDate": "2026-12-27"
    }
  }
}
```

[![MCP Inspector com os argumentos e o resultado de resumo_periodo no AGS de demonstração](inspector-summary.png)](inspector-summary.png)

</details>

<a name="totais_por_categoria"></a>

### Onde concentrei meus gastos?

`totais_por_categoria` · Agrupa por categoria e subcategoria. Para comparar com o mesmo trecho de meses anteriores, use `comparePreviousMonths` na consulta por data de compra.

**Alimentação** respondeu por R$ 4.000 dos R$ 4.650 do período (**86,02%**). Moradia somou os R$ 650 restantes.

<details>
<summary>Ver chamada e captura de <code>totais_por_categoria</code></summary>

```json
{
  "jsonrpc": "2.0",
  "id": 5,
  "method": "tools/call",
  "params": {
    "name": "totais_por_categoria",
    "arguments": {
      "fromDate": "2026-12-24",
      "toDate": "2026-12-27",
      "kind": "expense"
    }
  }
}
```

[![MCP Inspector com os argumentos e o resultado de totais_por_categoria no AGS de demonstração](inspector-categories.png)](inspector-categories.png)

</details>

<a name="lancamentos"></a>

### Quais despesas fixas aparecem no extrato?

`lancamentos` · Lista lançamentos individuais. Aceita filtros de categoria, recorrência, conta, cartão e situação, além de paginação.

O filtro de despesas fixas encontrou **Aluguel**, de **R$ 650**, em 27/12. Para investigar uma categoria, troque o filtro de recorrência por `categoryId` ou `subcategoryId`.

<details>
<summary>Ver chamada e captura de <code>lancamentos</code></summary>

```json
{
  "jsonrpc": "2.0",
  "id": 6,
  "method": "tools/call",
  "params": {
    "name": "lancamentos",
    "arguments": {
      "fromDate": "2026-12-24",
      "toDate": "2026-12-27",
      "kind": "expense",
      "recurrence": "fixed"
    }
  }
}
```

[![MCP Inspector com os argumentos e o resultado de lancamentos no AGS de demonstração](inspector-entries.png)](inspector-entries.png)

</details>

<a name="faturas"></a>

### Em qual fatura cairia uma compra feita hoje?

`faturas` · Consulta fechamento, vencimento, saldo em aberto e parcelas. Uma data de compra hipotética permite identificar a primeira fatura disponível.

Uma compra em 26/12/2026 cairia na fatura de **janeiro de 2027** do Cartão Aurora, com vencimento em **05/01/2027**. A fatura já soma **R$ 4.000**.

<details>
<summary>Ver chamada e captura de <code>faturas</code></summary>

```json
{
  "jsonrpc": "2.0",
  "id": 7,
  "method": "tools/call",
  "params": {
    "name": "faturas",
    "arguments": {
      "fromMonth": "2027-01",
      "toMonth": "2027-01",
      "hypotheticalPurchaseDate": "2026-12-26"
    }
  }
}
```

[![MCP Inspector com os argumentos e o resultado de faturas no AGS de demonstração](inspector-invoice.png)](inspector-invoice.png)

</details>

<a name="limites_cartao"></a>

### Uma compra de R$ 1.200 em três vezes cabe no cartão?

`limites_cartao` · Mostra limite total, usado, livre e percentual comprometido por cartão. As parcelas futuras também comprometem o limite.

O cartão tem limite de **R$ 5.000**, dos quais **R$ 4.000** já estão comprometidos. Os **R$ 1.000** livres cobrem a primeira parcela de R$ 400. Para autorizar a compra inteira, faltariam **R$ 200** de limite.

<details>
<summary>Ver chamada e captura de <code>limites_cartao</code></summary>

```json
{
  "jsonrpc": "2.0",
  "id": 8,
  "method": "tools/call",
  "params": {
    "name": "limites_cartao",
    "arguments": {}
  }
}
```

[![MCP Inspector com os argumentos e o resultado de limites_cartao no AGS de demonstração](inspector-limits.png)](inspector-limits.png)

</details>

<a name="gastos_compartilhados"></a>

### Quanto Lia ainda precisa me reembolsar?

`gastos_compartilhados` · Separa despesas atribuídas a cada pessoa, reembolsos esperados, recebimentos confirmados e valores pendentes por fatura.

Da compra compartilhada de **R$ 200**, Lia ficou com 60%. Os **R$ 120** continuam pendentes. O titular ainda precisa cobrir toda a fatura.

<details>
<summary>Ver chamada e captura de <code>gastos_compartilhados</code></summary>

```json
{
  "jsonrpc": "2.0",
  "id": 9,
  "method": "tools/call",
  "params": {
    "name": "gastos_compartilhados",
    "arguments": {
      "fromMonth": "2027-01",
      "toMonth": "2027-01",
      "personName": "Lia"
    }
  }
}
```

[![MCP Inspector com os argumentos e o resultado de gastos_compartilhados no AGS de demonstração](inspector-shared.png)](inspector-shared.png)

</details>

<a name="comparar_cashback"></a>

### Qual banco me devolveu mais dinheiro?

`comparar_cashback` · Compara cashback por banco e cartão, em reais e pela taxa efetiva. Mostra quanto foi previsto, ficou a receber e teve recebimento confirmado.

O Banco Órbita tem **R$ 40 previstos** e **R$ 0 recebidos**. Para comparar bancos pelo retorno efetivo, escolha um intervalo com recebimentos confirmados em mais de um banco.

<details>
<summary>Ver chamada e captura de <code>comparar_cashback</code></summary>

```json
{
  "jsonrpc": "2.0",
  "id": 10,
  "method": "tools/call",
  "params": {
    "name": "comparar_cashback",
    "arguments": {
      "fromMonth": "2027-01",
      "toMonth": "2027-01"
    }
  }
}
```

[![MCP Inspector com os argumentos e o resultado de comparar_cashback no AGS de demonstração](inspector-cashback.png)](inspector-cashback.png)

</details>

[Voltar às dez ferramentas ↑](#catalogo)

<a name="permissoes"></a>

## O que cada assistente pode ver

No AGS, abra **Configurações → Conexões MCP**. Neste exemplo, o assistente de planejamento consulta saldos, extrato de caixa e projeções. O de gastos recebe o resumo e os totais por categoria. O de cartões acompanha faturas, limites e cashback.

[![Tela de Conexões MCP do AGS com autorizações distintas para três clientes, datas de validade e ações para revisar ou revogar o acesso](connections.png)](connections.png)

Você pode liberar apenas os totais por categoria quando quiser uma análise sem a lista de compras. A permissão de cada ferramenta abrange **todas as contas e todo o histórico** que ela consulta. Os filtros da chamada servem para escolher o recorte da análise.

<details>
<summary>Ver a escolha das permissões no AGS</summary>

![Janela Nova conexão MCP com resumo do período e agrupamento por categoria marcados e extrato individual desmarcado](permissions.png)

</details>

O serviço começa desligado e você pode revogar cada acesso. O cliente consulta a API pela rede privada ou VPN. O AGS lê os dados com um usuário exclusivo do PostgreSQL. O assistente pode enviar os resultados ao provedor que você escolheu.

<a name="conectar"></a>

## Teste na sua instalação

1. [Prepare o servidor e o certificado HTTPS](../web/docker-deployment.md#mcp-privado-com-docker-204). Em **Conexões MCP**, ative o serviço e crie uma autorização exclusiva para o teste. Marque **Saldos das contas** para começar.
2. Abra o [MCP Inspector](https://github.com/modelcontextprotocol/inspector) localmente com `npx @modelcontextprotocol/inspector`. Selecione **Streamable HTTP**, copie o endereço HTTPS que o AGS exibe em Conexões MCP e configure a credencial **Bearer** na autenticação do cliente.
3. Conecte e abra **Tools**. A descoberta por `tools/list` mostra apenas as ferramentas autorizadas. Com uma única permissão, a lista deve mostrar apenas `saldos`.
4. Selecione `saldos`, informe `{}` em **Edit as JSON** e clique em **Execute Tool**. Confira o saldo da mesma conta e data no AGS. Para testar outras consultas, ajuste as permissões e atualize o catálogo.

<details>
<summary>Ver o pedido de descoberta e a chamada de saldos em JSON-RPC</summary>

Depois de `initialize` e `notifications/initialized`, o cliente envia estes pedidos a `/mcp`.

```json
{
  "jsonrpc": "2.0",
  "id": 11,
  "method": "tools/list",
  "params": {}
}
```

```json
{
  "jsonrpc": "2.0",
  "id": 12,
  "method": "tools/call",
  "params": {
    "name": "saldos",
    "arguments": {}
  }
}
```

</details>

As chamadas do Inspector passaram por uma ponte local até o endpoint `/mcp` do AGS em ambiente de integração, com uma base de testes PostgreSQL descartável. A conexão de demonstração tinha as dez permissões. As [correções de projeção e faturamento](https://github.com/adnerscarpelini/ags-controle-financeiro/pull/218) estão incluídas nesta demonstração.

[Configurar os clientes](../web/mcp-clients.md) · [Roteiro de decisões financeiras](../web/mcp-usage-guide.md) · [Arquitetura e permissões](../architecture/mcp.md) · [Galeria do aplicativo](../screenshots/README.md) · [Voltar ao projeto](../../README.md)
