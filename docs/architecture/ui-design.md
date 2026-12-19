# Design da interface

## Decisão

Design system oficial **Google Material Design 3** (Material You / Android moderno) com **tema escuro como padrão**, hierarquia por **superfícies tonais** de semente **roxa** — reservada à marca, ação principal, foco, seleção e indicadores ativos — ([#171](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/171)), em Blazor com [MudBlazor](ui-library.md). Todas as cores vêm de tokens declarados como variáveis CSS num único arquivo (`--color-accent`, `--color-background`…). A interface é responsiva, oferece navegação nativa Android M3 no celular e é instalável como PWA (#38). O tema pode ser escuro, claro ou automático ([preferências](../preferences/settings.md)).

**Estado:** layout, tokens e navegação implementados (#5), com a interface do lote #95 a #103, as evoluções visuais da #112 e da #154 e a migração completa para o Google Material Design 3 na [#171](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/171); ver [layout-and-navigation.md](../web/layout-and-navigation.md).

## Princípios de todas as telas

Aprovados na [#95](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/95):

- **Muito fácil de usar:** cada tela tem um objetivo claro e uma única ação principal em destaque.
- **Clean, moderna e minimalista, mas poderosa:** o essencial primeiro, com filtros, opções e detalhes a um clique, sem remover funcionalidades.
- **Textos explícitos:** títulos, menus e botões dizem o que fazem, como "Nova despesa", e evitam termos técnicos.
- **Ícones com significado:** sempre com rótulo visível nos menus. Botão só com ícone exige tooltip e nome acessível.
- **Tooltip em tudo que possa gerar dúvida:** campos, situações, totais e ações com efeito financeiro, com mouse, teclado e toque (`HelpTip`).
- **Tabelas como padrão de consulta:** ordenação, paginação e ações por linha. Formulários abrem somente quando pedidos.
- **Estados claros:** tela vazia com orientação e ação (`EmptyState`), carregamento, sucesso e erro em linguagem simples.

## Linguagem visual

Originalmente definida na [#112](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/112) e recolorida para o roxo na [#154](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/154), a linguagem visual foi migrada na [#171](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/171) para o **Google Material Design 3**, mantendo intactas todas as regras financeiras, telas e fluxos:

- **Hierarquia por superfícies tonais:** a separação entre fundo, navegação, cards, caixas internas e janelas vem dos degraus tonais do M3 (`Surface` → `SurfaceContainerLow` → `SurfaceContainer` → `SurfaceContainerHigh` → `SurfaceContainerHighest`), com sombras neutras M3 (sem sombra neon). Bordas visíveis (`Outline` / `OutlineVariant`) ficam para campos *Outlined*, divisórias sutis e botões com contorno. Nunca card dentro de card: dentro de um card, subcaixas usam `SurfaceContainerHighest` (`--color-surface-raised`).
- **Um só destaque tonal:** o card de saldo das contas correntes do Dashboard (`panel-highlight`) usa a superfície tonal `PrimaryContainer` com texto em `OnPrimaryContainer` (estilo Google Wallet), sem degradê.
- **Roxo só onde conta:** a ação principal da tela usa botão preenchido (*Filled*, fundo `AccentSolid`, texto branco). Ações secundárias repetidas em cards ou linhas (como em Cartões e Planejamento) usam botão tonal (`SecondaryContainer`), contorno (*Outlined*), texto (*Text*) ou perigo tonal (*Danger Tonal*), sem competir com a ação principal. Verde fica para receitas e vermelho para despesas.
- **Botões, ripple e controles M3:** *ripple* nativo do MudBlazor e camadas de estado (*state layers*) reabilitados; botões em pílula (`9999px`), sem caixa alta, com 38 px no computador e 44 px no celular; campos *Outlined* com cantos de 12 px; `MudSwitch` no formato M3 (`48 × 28px`); `MudDialog` com cantos de 28 px no computador e tela cheia no celular; `MudSnackbar` com superfície inversa (`InverseSurface` / `InverseOnSurface`).
- **Chips e etiquetas:** chips de filtro têm cantos de 8 px e marca de seleção em `SecondaryContainer`. Situações (Aberta, Fechada, Paga, Pendente, Atrasado) são etiquetas com bolinha e fundo suave da cor da situação (`tag-open`, `tag-closed`, `tag-paid`, `tag-pending`, `tag-late`).
- **Ícones de assunto:** no Dashboard, o título de cada card tem um ícone num quadrado suave (`heading-icon`); as pendências mostram a data num bloco com dia e mês.
- **Valores:** em toda a aplicação, despesa em vermelho, receita em verde, saldo pelo sinal e zero em cor neutra (`ValueColor`). Saldo restante de fatura fica vermelho e crédito verde; pagamento de fatura e transferência são neutros. Metas de planejamento são orçamento e ficam neutras.
- **Tipografia:** **Roboto Flex** variável local (licença SIL OFL 1.1), dígitos tabulares (`tabular-nums` / `"tnum"`), 14 px no corpo, títulos e valores de destaque com hierarquia clara.
- **Tabelas:** cabeçalho em caixa alta pequena, linhas finas (`OutlineVariant`), valores em negrito e ações reveladas ao passar o mouse ou receber foco. Em toque, as ações ficam em menu. A situação aparece num círculo suave da cor dela.
- **Botões:** sempre à direita, no topo ou no rodapé de telas, janelas e formulários (`page-head-actions`, `form-actions`, `mud-dialog-actions`). Exceções: login, estado vazio centralizado e ações de um card ou linha.
- **Ajuda:** todas as explicações continuam em `HelpTip`, com o ícone discreto.

## Dashboard

O Dashboard tem duas faixas (#143). **Hoje**, sem mês, abre com dois cards lado a lado: o saldo atual das contas correntes, com o total em destaque (poupança e investimentos não aparecem nem entram no total), e as faturas a pagar (#144), com o restante de cada fatura em destaque e "Total · abatido" abaixo; seguem os próximos dias e os atrasados. **Mês** tem o seletor de mês à direita do título da faixa, os totais do mês (Receitas, Gasto no mês e A pagar no mês) e as tabelas de categorias. Detalhes em [Dashboard: faixas Hoje e Mês](../reports/dashboard.md).

## Recorte do logo

A imagem aparece numa área quadrada com o círculo final marcado: arrastar posiciona, a roda do mouse e o controle deslizante mudam o zoom, e "Preencher" ou "Ajustar" definem o enquadramento. O arquivo é lido direto no navegador só para exibir (`js/logo-crop.js`); o recorte salvo continua no servidor, com os mesmos valores de zoom e posição. Pelo teclado, a posição segue disponível em controles de intervalo.

## Controles sem aparência do sistema

Nenhum controle aberto pode ter a aparência do Windows ou do navegador. `wwwroot/js/pickers.js` mantém os elementos HTML e o `@bind` do Blazor, mas substitui a parte aberta: lista do select, calendário, seletor de mês, sugestões de `datalist`, mensagens de validação e dicas de `title`. Ao escolher, grava o valor no campo e dispara `input` e `change`.

Na lista do select, uma `<option>` pode ter `data-list-label`: esse texto aparece só na lista aberta, e o campo fechado continua mostrando o texto da option. Sem o atributo, a lista usa o texto da option. Serve para encurtar itens quando o título do `optgroup` já diz o que o texto fechado precisa dizer, como o tipo da subcategoria em Descrições ([#160](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/160)).

A data digitada não chega ao Blazor a cada tecla ([#127](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/127)). Enquanto os segmentos estão pela metade o campo nativo vale vazio, e o `@bind` de um `DateOnly` trocaria esse vazio por 01/01/0001. `pickers.js` retém os eventos do teclado e só entrega o valor ao sair do campo ou no Enter. Data incompleta ou obrigatória vazia não é entregue: num formulário a validação avisa ao salvar; fora dele o campo volta ao último valor. Campo ligado a `DateOnly` sem nulo precisa de `required`.

A exceção é a janela de escolha de arquivos, que pertence ao sistema operacional. O campo em si segue os tokens.

Os campos de valor formatam em reais enquanto se digita, com os dígitos entrando pela direita: 123456 vira `1.234,56` (`wwwroot/js/money-mask.js`, [#121](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/121)). Ao entrar no campo, o valor fica selecionado, e os dígitos entram sempre pelo fim, mesmo depois de clicar no meio ou usar as setas. Onde o campo aceita negativo, o sinal de menos inverte o sinal. O script também devolve o foco ao campo em AutoFocus, porque a janela da biblioteca e o menu que a abriu o tiram dele.

## Paleta

| Token | Papel M3 | Claro | Escuro | Uso |
| --- | --- | --- | --- | --- |
| `Background` | `Surface` | `#FCF8FF` | `#100F15` | fundo da janela |
| `Sidebar` | `SurfaceContainerLow` | `#F8F5FC` | `#15141C` | Navigation Drawer, Navigation Rail, Top App Bar e Bottom Navigation Bar |
| `Card` | `SurfaceContainer` | `#FFFFFF` | `#191821` | cards de seções, totais e entidades |
| `Surface` | `SurfaceContainerHigh` | `#F5F2FA` | `#1E1C27` | `MudDialog`, menus flutuantes e controles abertos de `pickers.js` |
| `SurfaceRaised` | `SurfaceContainerHighest` | `#F3F0F8` | `#23212D` | subcaixas internas, trilhos e superfície neutra elevada |
| `Border` | `OutlineVariant` | `#E3DFEC` | `#2C2938` | bordas sutis, linhas de tabela e divisórias |
| `BorderStrong` | `Outline` | `#79747E` | `#8E8A99` | campos *Outlined*, botões com contorno, chips e bordas tracejadas |
| `TextPrimary` | `OnSurface` | `#1C1B20` | `#E6E1EC` | texto principal |
| `TextSecondary` | `OnSurfaceVariant` | `#49454F` | `#ACA7B8` | rótulos e texto secundário |
| `Accent` | `Primary` | `#6242E8` | `#CFBCFF` | link, foco, texto/ícone de destaque e seleção |
| `AccentHover` | `Primary` (hover) | `#5232D6` | `#DECFFF` | hover do link |
| `AccentSolid` | `Primary` (Filled) | `#6242E8` | `#6847EC` | fundo do botão principal (*Filled*), chave ligada e dia escolhido, com texto branco (`OnAccent`) |
| `AccentSolidHover` | `Primary` (Filled hover) | `#5232D6` | `#5D3CE0` | hover do botão principal |
| `PrimaryContainer` | `PrimaryContainer` | `#EDE6FF` | `#2A2048` | card de destaque do Dashboard (`panel-highlight`) e FAB tonal |
| `OnPrimaryContainer` | `OnPrimaryContainer` | `#20005F` | `#EADDFF` | texto e ícone sobre `PrimaryContainer` |
| `SecondaryContainer` | `SecondaryContainer` | `#E8DEF8` | `#3B3548` | pílula ativa da navegação, chip selecionado e botões tonais |
| `OnSecondaryContainer` | `OnSecondaryContainer` | `#1D192B` | `#E8DEF8` | texto e ícone sobre `SecondaryContainer` |
| `InverseSurface` | `InverseSurface` | `#313036` | `#E6E1EC` | fundo de `MudSnackbar` e tooltips inversos |
| `InverseOnSurface` | `InverseOnSurface` | `#F4EFF7` | `#1C1B20` | texto sobre `InverseSurface` |
| `Income` | Semântico (receita) | `#0E6E3A` | `#5EE09B` | receitas |
| `Expense` | `Error` | `#B3261E` | `#FF897D` | despesas, atraso, excesso e erro |
| `Warning` | Semântico (alerta) | `#7A4F00` | `#F7BE52` | pendências, fatura Fechada e alertas |
| `Info` | Semântico (dica) | `#175CD3` | `#82B8FF` | notificações de dica (#165) |

Cores de banco, só no texto: Itaú `#FB923C`, Nubank `#A78BFA`, Bradesco `#F87171` (no tema claro: `#9A3412`, `#6D28D9` e `#B91C1C`).

Tokens de camadas de estado (`--color-fill`, `--color-fill-strong`, `--color-accent-soft`, `--color-income-soft`, `--color-expense-soft`, `--color-warning-soft`, `--color-info-soft` e `--color-glow`) cuidam de *hover*, foco, etiquetas e ícones de situação. As sombras neutras M3 ficam em `--shadow-card`, `--shadow-elev-1`, `--shadow-raised` e `--shadow-segment` (com `--shadow-accent` apontando para `--shadow-elev-1`, sem brilho neon). Os valores completos estão em `tokens.css`.

## Regras

- Fonte **Roboto Flex** variável servida pela própria aplicação (`wwwroot/fonts/roboto-flex-latin-variable.woff2` e `roboto-flex-latin-ext-variable.woff2`, licença SIL OFL 1.1 em `RobotoFlex-LICENSE.txt`); nada é carregado de CDN.
- No computador (`>= 768 px`), o menu lateral funciona como *M3 Navigation Drawer* (256 px) e recolhe para *M3 Navigation Rail* (80 px, pílula ativa `56 × 32 px`). Abaixo de 768 px, a aplicação usa navegação **Android Material Design 3**: *Top App Bar* (botão `☰` para a gaveta modal com os demais destinos, título, ocultar valores e notificações), *Bottom Navigation Bar* fixa (`80 px`, com `Início`, `Lançamentos`, `Cartões` e `Planejamento` e pílula ativa `64 × 32 px`) e FAB **+ Novo** em *squircle* (`16 px`) acima da barra inferior, sem rolagem horizontal (`overflow-x: clip`). Alvos de toque com pelo menos 44 px.
- No celular, janelas de formulário ocupam a tela inteira, com as ações fixas no rodapé (`AppDialogs`). Tabelas viram linhas com rótulos (`AppTables`): o rótulo fica inteiro à esquerda e, na descrição, título e observação ficam empilhados à direita ([#158](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/158)). O ícone de ajuda continua na linha do título da página; em Lançamentos, cada linha mostra descrição, data, situação e valor, com as ações em menu e a ordenação em um seletor. Planejamento e a visão de 19 meses mantêm a primeira coluna fixa, com os meses rolando na horizontal.
- Gráficos com uma biblioteca web escolhida na issue que os introduz, usando as mesmas cores. Valores com dígitos tabulares e alinhados à direita.
- Cultura `pt-BR`: `R$ 1.234,56` e `dd/MM/yyyy`.
- Escala de formas Material Design 3: pílula (`9999px`) em botões e indicadores ativos de navegação, `8px` em chips de filtro, `12px` em campos *Outlined* e snackbars, `16px` em FAB (*squircle*) e menus/`pickers.js`, `20px` em cards de total, `24px` em cards de seção/entidade e `28px` em janelas (`MudDialog`); espaçamento em múltiplos de 4; elevação neutra M3.
- Cor nunca é o único sinal: valores negativos também levam o sinal de menos.
- O tema claro reaproveita os mesmos tokens: cada um é `light-dark(claro, escuro)` e `data-theme` (`dark`, `light` ou `auto`) no `<html>` escolhe o lado (#69). O escuro continua o padrão.
- Todo texto precisa de contraste mínimo 4,5:1 (WCAG AA) nos dois temas, inclusive o branco do botão principal sobre `AccentSolid` e os pares `OnPrimaryContainer`/`PrimaryContainer` e `OnSecondaryContainer`/`SecondaryContainer`; `UiTokensTests` verifica.

## Logo

O arquivo `logo.png` na raiz do repositório (1254 × 1254 px, fundo transparente) é a imagem oficial do projeto, recolorida para o roxo na [#154](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/154): aparece no README e é a base do favicon e dos ícones do PWA, gerados a partir dele nos tamanhos necessários.

O favicon já está entregue; os ícones/manifesto instaláveis dependem da #38.

## Cadastros visuais implementados

- [Logo opcional de banco (#54)](../accounts/bank-logos.md): recorte circular com prévia, posição e zoom, PNG 256 × 256 com transparência externa e referência local autenticada. O contrato permite reutilização futura em relatórios.
- [Carteira visual (#55)](../accounts/card-wallet.md): componente HTML/CSS com dados atuais do cadastro, face de proporção aproximada de 1,6:1, detalhes e ações sempre visíveis. A grade se adapta ao celular, com foco e alvos de 44 pixels.
- [Arquivamento (#53)](../accounts/archiving.md): contas/cartões saem das listas padrão e novas seleções, com consulta e restauração explícitas. Histórico, saldos e faturas continuam acessíveis.

As imagens de logo enviadas pelo usuário são arquivos, não novos valores literais de cor
nos componentes. Cores institucionais em CSS continuam restritas ao texto conforme a regra acima.
