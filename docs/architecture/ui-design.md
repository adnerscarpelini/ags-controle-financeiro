# Design da interface

## Decisão

Design system oficial **Google Material Design 3** (Material You / Android moderno) com **tema escuro como padrão**, hierarquia por **superfícies tonais** de semente **roxa** — reservada à marca, ação principal, foco, seleção e indicadores ativos — ([#171](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/171)), em Blazor com [MudBlazor](ui-library.md). Todas as cores vêm de tokens declarados como variáveis CSS num único arquivo (`--color-accent`, `--color-background`…). A interface é responsiva, oferece navegação nativa Android M3 no celular e é instalável como PWA (#38). O tema pode ser escuro, claro ou automático ([preferências](../preferences/settings.md)).

**Estado:** layout, tokens e navegação implementados (#5), com a interface do lote #95 a #103, as evoluções visuais da #112 e da #154, a adoção do Material Design 3 na [#171](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/171) e o refinamento visual dos padrões compartilhados e do Dashboard. Ver [layout e navegação](../web/layout-and-navigation.md) e [galeria de telas](../screenshots/README.md).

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

- **Hierarquia por superfícies tonais.** A separação entre fundo, navegação, cards, caixas internas e janelas vem dos degraus tonais do M3 (`SurfaceContainerLowest` → `Surface` → `SurfaceContainerLow` → `SurfaceContainer` → `SurfaceContainerHigh` → `SurfaceContainerHighest`). Painéis preenchidos usam a diferença de tom, painéis delineados usam `OutlineVariant` e menus e janelas usam elevação neutra. Dentro de um painel, subcaixas e trilhos recebem uma superfície tonal apropriada.
- **Ênfase do saldo.** O cabeçalho do painel de contas correntes (`balance-overview`) usa `PrimaryContainer` e `OnPrimaryContainer`, com o saldo em tipografia de exibição. As linhas de contas permanecem na superfície neutra do painel.
- **Ações.** O botão principal da tela e o FAB usam `AccentSolid` com texto branco. Ações secundárias em cards ou linhas usam `SecondaryContainer`, contorno, texto ou perigo tonal. Os valores financeiros empregam os papéis semânticos descritos abaixo.
- **Botões, ripple e controles M3.** *Ripple* do MudBlazor e camadas de estado de hover e pressão. Botões em pílula (`9999px`), com altura de referência de 40 px no computador e 48 px no celular. Campos delineados com altura de 48 px e cantos de 8 px. `MudSwitch` no formato M3 (`48 × 28px`), `MudDialog` com cantos de 28 px no computador e tela cheia no celular, `MudSnackbar` com superfície inversa (`InverseSurface` / `InverseOnSurface`).
- **Chips e etiquetas:** chips de filtro têm cantos de 8 px e marca de seleção em `SecondaryContainer`. Situações (Aberta, Fechada, Paga, Pendente, Atrasado) são etiquetas com bolinha e fundo suave da cor da situação (`tag-open`, `tag-closed`, `tag-paid`, `tag-pending`, `tag-late`).
- **Ícones de assunto.** Ícones Material Outlined identificam as seções no Dashboard. O bloco com dia e mês identifica pendências; o estado vazio da agenda ganha texto e ícone de confirmação.
- **Valores.** Use `ValueColor` para saldo, receita, obrigações, previsões e atrasos. Despesas regulares, transferências, pagamentos, saldos positivos, obrigações e valores de tabelas ficam neutros. O verde suave realça receitas em destaque, recebimentos e créditos de fatura. O terciário azul acinzentado distingue cashback e reembolso previstos, previsões do planejamento e gráficos de despesas. Vermelho suave indica saldo negativo, atraso, excesso e erro. Campos monetários de entrada usam texto neutro, inclusive em despesas. Sinais, rótulos e situações permanecem explícitos.
- **Tipografia.** **Roboto Flex** variável local (licença SIL OFL 1.1), dígitos tabulares (`tabular-nums` / `"tnum"`). A escala usa exibição de 36 px, título de página de 28 px, títulos de 22 e 16 px, corpo de 14 px, rótulo de 12 px e valor de 26 px, com adaptação no celular.
- **Tabelas.** Cabeçalhos tonais em `Surface`, textos em caixa normal, divisórias finas, valores alinhados à direita e ações compactas por linha, com ênfase ao passar o ponteiro ou receber foco. Em toque, as ações ficam em menu. A situação aparece num ícone acompanhado de nome acessível e, quando necessário, um rótulo visível.
- **Botões:** sempre à direita, no topo ou no rodapé de telas, janelas e formulários (`page-head-actions`, `form-actions`, `mud-dialog-actions`). Exceções: login, estado vazio centralizado e ações de um card ou linha.
- **Ajuda e estado de carregamento.** `HelpTip` usa tooltip inverso e mantém os controles acessíveis por teclado. `LoadingState` mostra progresso indeterminado com mensagem de status enquanto informações do Dashboard são carregadas.
- **Acessibilidade.** Tokens de foco e rolagem, estados de interação, drawer móvel inerte quando fechado e redução das animações e transições conforme `prefers-reduced-motion`. O sistema de cores usa pares testados de conteúdo e superfície.

## Dashboard

O Dashboard tem duas faixas (#143). **Hoje**, sem mês, usa uma grade de duas colunas independentes em telas largas, com posição atual e agenda na esquerda e faturas a pagar na direita. O saldo das contas correntes tem cabeçalho tonal próprio e a agenda tem valores alinhados, divisórias e estado vazio compacto. As faturas mantêm em destaque o restante e o detalhe "Total · abatido". Em telas de até 1050 px as seções se empilham. **Mês** tem seletor junto ao título, os totais do mês (Receitas, Gasto no mês e A pagar no mês) e as tabelas de categorias. Detalhes em [Dashboard: faixas Hoje e Mês](../reports/dashboard.md).

## Recorte do logo

A imagem aparece numa área quadrada com o círculo final marcado: arrastar posiciona, a roda do mouse e o controle deslizante mudam o zoom, e "Preencher" ou "Ajustar" definem o enquadramento. O arquivo é lido direto no navegador só para exibir (`js/logo-crop.js`); o recorte salvo continua no servidor, com os mesmos valores de zoom e posição. Pelo teclado, a posição segue disponível em controles de intervalo.

## Controles sem aparência do sistema

Nenhum controle aberto pode ter a aparência do Windows ou do navegador. `wwwroot/js/pickers.js` mantém os elementos HTML e o `@bind` do Blazor, mas substitui a parte aberta: lista do select, calendário, seletor de mês, sugestões de `datalist`, mensagens de validação e dicas de `title`. Ao escolher, grava o valor no campo e dispara `input` e `change`.

Na lista do select, uma `<option>` pode ter `data-list-label`: esse texto aparece só na lista aberta, e o campo fechado continua mostrando o texto da option. Sem o atributo, a lista usa o texto da option. Serve para encurtar itens quando o título do `optgroup` já diz o que o texto fechado precisa dizer ([#160](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/160)).

Para seleção pesquisável de subcategorias, `Components/Common/SubcategoryPicker.razor` ([#177](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/177), [#178](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/178)) implementa um combobox ARIA 1.2 com os mesmos tokens visuais, busca sem acentos em `pt-BR`, navegação por teclado (`↑`/`↓`, `Enter`, `Esc`) e botão para limpar a seleção. `pickers.js` intercepta `ArrowDown`/`ArrowUp` e, quando o menu está aberto, `Enter`/`Escape` nesse combobox para evitar envio acidental do formulário ou movimentação indevida do cursor.

A data digitada não chega ao Blazor a cada tecla ([#127](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/127)). Enquanto os segmentos estão pela metade o campo nativo vale vazio, e o `@bind` de um `DateOnly` trocaria esse vazio por 01/01/0001. `pickers.js` retém os eventos do teclado e só entrega o valor ao sair do campo ou no Enter. Data incompleta ou obrigatória vazia não é entregue: num formulário a validação avisa ao salvar; fora dele o campo volta ao último valor. Campo ligado a `DateOnly` sem nulo precisa de `required`.

A exceção é a janela de escolha de arquivos, que pertence ao sistema operacional. O campo em si segue os tokens.

Os campos de valor (`Components/Common/MoneyField.razor`) formatam em reais enquanto se digita, com os dígitos entrando pela direita: 123456 vira `1.234,56` (`wwwroot/js/money-mask.js`, [#121](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/121), [#176](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/176)). Quando o valor é zero, o campo inicia vazio exibindo `0,00` como placeholder, em vez de preencher `0,00` como texto editável. Ao entrar no campo, o cursor vai para o fim sem selecionar o texto — evitando alças de seleção no celular e abrindo direto o teclado numérico (`inputmode="decimal"`) — e os dígitos entram sempre pelo fim, mesmo depois de clicar no meio ou usar as setas. Onde o campo aceita negativo, o sinal de menos inverte o sinal. O script também devolve o foco ao campo em AutoFocus, porque a janela da biblioteca e o menu que a abriu o tiram dele.

## Paleta

| Token | Papel M3 | Claro | Escuro | Uso |
| --- | --- | --- | --- | --- |
| `SurfaceLowest` | `SurfaceContainerLowest` | `#FFFFFF` | `#0A0A0D` | Superfície de menor elevação |
| `Background` | `Surface` | `#FCF8FF` | `#0E0E11` | Fundo da janela |
| `Sidebar` | `SurfaceContainerLow` | `#F8F5FC` | `#15151A` | Navegação e agenda do Dashboard |
| `Card` | `SurfaceContainer` | `#FFFFFF` | `#1C1B22` | Painéis, totais e entidades |
| `Surface` | `SurfaceContainerHigh` | `#F5F2FA` | `#222128` | Janelas, menus e cabeçalhos de tabelas |
| `SurfaceRaised` | `SurfaceContainerHighest` | `#F3F0F8` | `#28272F` | Trilhos, subcaixas e superfície elevada |
| `Border` | `OutlineVariant` | `#E3DFEC` | `#34333D` | Divisórias e contornos discretos |
| `BorderStrong` | `Outline` | `#79747E` | `#8F8C9A` | Campos, botões com contorno e chips |
| `TextPrimary` | `OnSurface` | `#1C1B20` | `#EAE8EF` | Texto principal e valores neutros |
| `TextSecondary` | `OnSurfaceVariant` | `#49454F` | `#B7B3C1` | Rótulos, ícones e texto secundário |
| `Accent` | `Primary` | `#6242E8` | `#CBB2FF` | Links, foco e destaque |
| `OnPrimary` | `OnPrimary` | `#FFFFFF` | `#2D174E` | Texto e ícones sobre `Accent` |
| `AccentHover` | `Primary` (hover) | `#5232D6` | `#E0CCFF` | Hover de links |
| `AccentSolid` | `Primary` (Filled) | `#6242E8` | `#7748DF` | Ação principal, FAB, chave ligada e dia escolhido |
| `AccentSolidHover` | `Primary` (Filled hover) | `#5232D6` | `#8051EA` | Hover da ação principal |
| `OnAccent` | `OnPrimary` (Filled) | `#FFFFFF` | `#FFFFFF` | Texto sobre a variante sólida |
| `PrimaryContainer` | `PrimaryContainer` | `#EDE6FF` | `#35264E` | Cabeçalho do saldo das contas correntes |
| `OnPrimaryContainer` | `OnPrimaryContainer` | `#20005F` | `#F0E5FF` | Texto e ícones no cabeçalho tonal |
| `Secondary` | `Secondary` | `#62516F` | `#C5B5D5` | Ênfase secundária e ícones de estado vazio |
| `OnSecondary` | `OnSecondary` | `#FFFFFF` | `#30253C` | Conteúdo sobre `Secondary` |
| `SecondaryContainer` | `SecondaryContainer` | `#E8DEF8` | `#34274D` | Pílula ativa, chips selecionados e botões tonais |
| `OnSecondaryContainer` | `OnSecondaryContainer` | `#1D192B` | `#EADFFF` | Conteúdo sobre `SecondaryContainer` |
| `Tertiary` | `Tertiary` | `#435F77` | `#ABC8DC` | Previsões, gráficos de gastos e mapa de despesas |
| `OnTertiary` | `OnTertiary` | `#FFFFFF` | `#183447` | Conteúdo sobre `Tertiary` |
| `TertiaryContainer` | `TertiaryContainer` | `#D5E6F4` | `#253C4D` | Superfície tonal de terceira ênfase |
| `OnTertiaryContainer` | `OnTertiaryContainer` | `#183447` | `#D5E6F4` | Conteúdo sobre `TertiaryContainer` |
| `InverseSurface` | `InverseSurface` | `#313036` | `#EAE8EF` | Snackbar e tooltip inversos |
| `InverseOnSurface` | `InverseOnSurface` | `#F4EFF7` | `#1C1B20` | Conteúdo sobre `InverseSurface` |
| `Income` | Semântico (positivo) | `#0E6E3A` | `#91D5A7` | Receitas em destaque, recebimentos e créditos |
| `Error` / `Expense` | `Error` | `#B3261E` | `#F2A8A3` | Atraso, déficit, excesso e erro |
| `ErrorContainer` | `ErrorContainer` | `#FCE3E0` | `#49292B` | Superfície de conteúdo crítico |
| `OnErrorContainer` | `OnErrorContainer` | `#791E1C` | `#FBDAD6` | Conteúdo sobre `ErrorContainer` |
| `Warning` | Semântico (alerta) | `#7A4F00` | `#E8C477` | Pendências, fatura Fechada e alertas |
| `Info` | Semântico (dica) | `#175CD3` | `#A4C7FF` | Notificações informativas |

Cores de banco, só no texto: Itaú `#FB923C`, Nubank `#A78BFA`, Bradesco `#F87171` (no tema claro: `#9A3412`, `#6D28D9` e `#B91C1C`).

Tokens de camadas de estado (`--color-fill`, `--color-fill-strong`, `--color-accent-soft`, `--color-income-soft`, `--color-expense-soft`, `--color-warning-soft` e `--color-info-soft`) derivam das cores semânticas e cuidam de hover, foco, etiquetas e ícones. Os estados desabilitados e a barra de rolagem também têm tokens próprios. `--shadow-card` usa apenas elevação tonal por padrão. `--shadow-elev-1`, `--shadow-raised` e `--shadow-segment` definem as sombras neutras. Os valores completos estão em `tokens.css`.

## Regras

- Fonte **Roboto Flex** variável servida pela própria aplicação (`wwwroot/fonts/roboto-flex-latin-variable.woff2` e `roboto-flex-latin-ext-variable.woff2`, licença SIL OFL 1.1 em `RobotoFlex-LICENSE.txt`); nada é carregado de CDN.
- No computador (`>= 768 px`), o menu lateral funciona como *M3 Navigation Drawer* (256 px) e recolhe para *M3 Navigation Rail* (80 px, pílula ativa `56 × 32 px`). Abaixo de 768 px a aplicação usa *Top App Bar* com logo, título, gaveta, notificações e ocultação de valores, *Bottom Navigation Bar* fixa (80 px, quatro destinos e pílula ativa `64 × 32 px`) e FAB **+ Novo** de 16 px acima da barra inferior. A gaveta fechada fica inerte, e os controles principais de toque usam 48 px.
- No celular, janelas de formulário ocupam a tela inteira, com as ações fixas no rodapé (`AppDialogs`). Tabelas viram linhas com rótulos (`AppTables`): o rótulo fica inteiro à esquerda e, na descrição, título e observação ficam empilhados à direita ([#158](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/158)). O ícone de ajuda continua na linha do título da página; em Lançamentos, cada linha mostra descrição, data, situação e valor, com as ações em menu e a ordenação em um seletor. Planejamento e a visão de 19 meses mantêm a primeira coluna fixa, com os meses rolando na horizontal.
- Gráficos e barras de progresso usam os tokens do sistema. Valores com dígitos tabulares e alinhados à direita em tabelas e listagens.
- Cultura `pt-BR`: `R$ 1.234,56` e `dd/MM/yyyy`.
- Escala de formas Material Design 3: pílula (`9999px`) em ações e indicadores de navegação, `8px` em chips e campos, `16px` em FAB, menus, cards de total e entidades, `20px` em painéis e `28px` em janelas (`MudDialog`). Espaçamentos em múltiplos de 4 e transições derivadas de tokens.
- Cor nunca é o único sinal: valores negativos também levam o sinal de menos.
- O tema claro reaproveita os mesmos tokens: cada um é `light-dark(claro, escuro)` e `data-theme` (`dark`, `light` ou `auto`) no `<html>` escolhe o lado (#69). O escuro continua o padrão.
- Os pares de cores dos componentes precisam de contraste mínimo de texto de 4,5:1 (WCAG AA), nos dois temas, inclusive `OnAccent`/`AccentSolid`, os papéis primário, secundário, terciário, erro e seus containers. `UiTokensTests` verifica os pares definidos, e `AppThemeTests` confere a sincronização com a biblioteca. A avaliação de contraste de tokens não substitui a verificação dos componentes renderizados.

## Logo

O arquivo `logo.png` da raiz (1261 × 1247 px, símbolo A roxo com gráfico de barras e fundo transparente) é a imagem oficial do projeto. Aparece no README. A marca de navegação e de login usa o favicon transparente de 64 px. Os ícones de 192 e 512 px têm o símbolo sobre uma superfície neutra arredondada. O Apple Touch Icon é opaco (180 px), e a versão maskable de 512 px mantém o símbolo no centro da área segura. Veja [PWA](../web/pwa.md).

## Cadastros visuais implementados

- [Logo opcional de banco (#54)](../accounts/bank-logos.md): recorte circular com prévia, posição e zoom, PNG 256 × 256 com transparência externa e referência local autenticada. O contrato permite reutilização futura em relatórios.
- [Carteira visual (#55)](../accounts/card-wallet.md): componente HTML/CSS com dados atuais do cadastro, face de proporção aproximada de 1,6:1, detalhes e ações sempre visíveis. A grade se adapta ao celular, com foco e alvos de 44 pixels.
- [Arquivamento (#53)](../accounts/archiving.md): contas/cartões saem das listas padrão e novas seleções, com consulta e restauração explícitas. Histórico, saldos e faturas continuam acessíveis.

As imagens de logo enviadas pelo usuário são arquivos, não novos valores literais de cor
nos componentes. Cores institucionais em CSS continuam restritas ao texto conforme a regra acima.
