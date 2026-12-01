# Descrições de lançamento

A [#10](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/10)
entrega cadastro, edição, busca, sugestões, desativação e mesclagem em
Cadastros > Descrições. A subcategoria padrão é opcional e precisa estar ativa.

A comparação de nomes usa decomposição Unicode, remove acentos, espaços e
pontuação e ignora caixa. Assim, `Loja Exemplo` e `LOJA-EXEMPLO` são equivalentes.
Duplicidades indicam o cadastro existente; um índice único protege gravações
concorrentes. Busca e sugestões usam a mesma normalização, por parte do nome.

Excluir oferece desativação com confirmação para preservar histórico. Mesclar
remove a origem e mantém a identidade do destino ativo numa transação. A mesclagem
transfere as referências dos lançamentos na mesma transação (#11). A proteção
da #50 rejeita integralmente uma mesclagem que alcance compras em fatura protegida.

## Tela de Descrições (#101)

`/cadastros/descricoes` abre na tabela, com busca pelo nome. A janela de criar e editar mostra as descrições parecidas já cadastradas. **Mesclar com outra** abre uma janela própria, que explica o efeito e pede a descrição a manter.

## Tipo da subcategoria padrão (#160)

Como despesas e receitas podem ter subcategorias de mesmo nome, a descrição mostra o tipo da subcategoria padrão ([#160](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/160)):

- Na janela Nova/Editar descrição, a lista **Subcategoria padrão** tem `Sem padrão` no topo, fora dos grupos, e as subcategorias nos grupos `Despesas`, `Receitas` e `Transferências`, nessa ordem. Só aparecem grupos com itens, cada um em ordem alfabética. Na lista aberta, o item mostra só `Categoria › Subcategoria`, porque o título do grupo já indica o tipo.
- Com a lista fechada, o campo mostra `Categoria › Subcategoria · Despesa` (ou `· Receita`, `· Transferência`). A coluna Subcategoria padrão da tabela em `/cadastros/descricoes` usa o mesmo texto.
- Um padrão desativado continua listado no grupo do seu tipo e selecionado.

O tipo é apenas informativo: a descrição aceita subcategoria de qualquer tipo, e o lançamento só sugere o padrão quando ele é do mesmo tipo do lançamento. Os textos vêm de `Components/Common/SubcategoryLabels.cs`, também usado nas abas de Categorias.
