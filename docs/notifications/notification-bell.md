# Sino de notificações

Origem: [#165](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/165). Módulo e persistência em
[notificações](../architecture/notifications.md).

## Onde fica

- **Computador:** no topo do menu lateral, ao lado da marca. A barra superior só existe no celular, e o topo da
  página já tem as ações alinhadas à direita; o sino no menu fica sempre visível sem disputar espaço com elas.
- **Celular:** na barra superior, à direita do "ocultar valores".
- Não há push, e-mail nem notificação do navegador.

## Contador

- Mostra quantas notificações **não lidas** existem nos últimos 30 dias (acima de 99, "99+").
- A cor é a da **maior criticidade entre as não lidas**. Sem não lidas, o sino fica neutro e sem contador.
- O nome acessível do botão diz o número ("Notificações: 3 não lidas").
- O contador é atualizado ao abrir a página, ao navegar e ao abrir a lista.

## Níveis

| Nível | Rótulo | Ícone | Cor (token) |
| --- | --- | --- | --- |
| `Critical` | Crítico | triângulo de alerta | `Expense`, com borda e fundo levemente vermelhos na lista e no conteúdo |
| `Warning` | Alerta | exclamação | `Warning` |
| `Info` | Dica | lâmpada | `Info` (azul, token criado para as notificações) |
| `Positive` | Positivo | marca de confirmado | `Income` |

A cor nunca é o único sinal: o ícone e o rótulo acompanham cada nível.

## Lista

- Abre num menu com as notificações dos últimos 30 dias, das mais recentes para as mais antigas.
- Cada linha tem ícone e rótulo do nível, título e data. As não lidas ficam em destaque (fundo e título em negrito)
  com um ponto roxo.
- Sem notificações, mostra "Nenhuma notificação".
- **Marcar todas como lidas** aparece quando há não lidas e zera o contador.

## Conteúdo

- Clicar numa notificação abre o conteúdo numa janela e a **marca como lida**; abrir uma já lida não muda nada.
- O conteúdo é desenhado a partir do JSON gravado: frases (com valores destacados), grupos de itens com total,
  "Gerada em dd/MM/yyyy HH:mm" e um atalho para a tela onde agir.
- Os valores saem no formato `R$ 1.234,56`, então o "ocultar valores" os mascara como em qualquer tela.
- Um conteúdo ilegível não impede a abertura: a janela mostra só o cabeçalho.

## Fora do escopo

Excluir, filtrar ou marcar como não lida. A geração e a retenção têm issues próprias (#166 a #169).
