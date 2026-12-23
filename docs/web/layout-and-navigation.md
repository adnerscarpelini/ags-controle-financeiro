# Layout e navegação

Origem: [#5](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/5), [#96](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/96) e [#171](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/171). As decisões de visual estão em [ui-design.md](../architecture/ui-design.md).

## Comportamento

- No computador (`>= 768 px`), o menu lateral segue o padrão **Material Design 3**: funciona como *Navigation Drawer* (256 px aberto, itens em pílula `9999px` com indicador ativo em `SecondaryContainer` e `+ Novo` como *Extended FAB* `16px`) e recolhe para *Navigation Rail* (80 px recolhido, pílula ativa `56 × 32 px` no ícone e FAB *squircle*), na ordem: Dashboard, Lançamentos, Lançamentos fixos, Contas, Cartões, [Cashback](../invoices/cashback.md) (#153), Planejamento, Relatórios, Reembolsos, Cadastros (Bancos, Categorias, Descrições e Pessoas), Mais opções (Anexos, Arquivos CSV e Backups) e Configurações. O item da tela aberta fica destacado, e o grupo dele aparece aberto.
- Aberto, o menu mostra ícone e rótulo, separa os destinos em Finanças e Organização e destaca a tela atual com `SecondaryContainer`. Recolhido, mostra ícones com tooltip, e os grupos abrem em menu flutuante. A escolha fica guardada neste navegador (`localStorage`), e sem armazenamento vale até recarregar.
- O botão **+ Novo** fica sempre visível e abre as janelas de Despesa, Receita, Despesa cartão e Transferência, sem sair da tela atual (#97). Ctrl+N abre o menu. Ao salvar, `EntryChangeNotifier` avisa a tela aberta, que recarrega sem recarregar a página.
- No rodapé ficam [Ocultar valores](hide-values.md) (também na barra superior do celular), Recolher menu, **Sobre** e **Sair** (veja [login.md](../identity/login.md)). Sobre ([#128](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/128)) abre uma janela com a versão em execução, o desenvolvedor e a página do projeto no GitHub; a versão vem do assembly, definida na publicação da imagem (`Hosting/AppVersion.cs`). Configurações também traz a troca de senha.
- A raiz `/` abre a tela inicial das preferências. `/cadastros` redireciona para `/cadastros/categorias`. `/pendentes` abre Lançamentos já filtrada (#98), `/transferencias` leva a Contas (#99), `/faturas` e `/compromissos` levam a Cartões (#100), `/cartoes?abrir=cashback` leva ao painel `/cashback` (#153), e `/cadastros/contas-cartoes` leva a Contas (#101).
- Abaixo de 768 px a navegação adota o padrão **Android Material Design 3** (#103, #171):
  - **Top App Bar** fixa com botão da gaveta modal (`☰`), símbolo da marca, título **AGS Finanças**, ocultar valores e sino de notificações.
  - **Bottom Navigation Bar** fixa (`80 px`, `MobileBottomNav.razor`) com os 4 destinos principais — **Início** (`/dashboard`), **Lançamentos** (`/lancamentos`), **Cartões** (`/cartoes`) e **Planejamento** (`/planejamento`) — destacando a rota ativa em pílula `64 × 32 px` (`SecondaryContainer`);
  - **Gaveta modal** acessível pelo botão da barra superior para todos os demais destinos, fechando ao escolher um item ou tocar na película escura. Quando fechada, `inert` retira os itens da sequência de foco.
  - **FAB `+ Novo`** em *squircle* (`16 px`) flutuando acima da barra inferior, com folga inferior no conteúdo para não encobrir o final da página;
  - conteúdo em largura inteira sem rolagem horizontal (`overflow-x: clip`), janelas em tela cheia com as ações no rodapé, tabelas em linhas com rótulos e alvos de toque principais de 48 px.
- A cultura da aplicação é `pt-BR` em todos os circuitos (`Program.cs`): `R$ 1.234,56` e `dd/MM/yyyy`, independentemente da cultura do sistema ou do navegador.
- Endereço inexistente responde 404 com a página **Página não encontrada** (`Components/Pages/NotFound.razor`), dentro do layout e com o menu. Sem login, o visitante vai para a tela de login.
- Nada vem da internet: CSS, JS e ícones do [MudBlazor](../architecture/ui-library.md), fonte **Roboto Flex** e demais recursos são servidos pela própria aplicação.
- A estrutura usa `MudLayout`, `MudAppBar`, `MudDrawer`, `MudMainContent` e `MobileBottomNav`. A barra superior, a barra inferior e o FAB flutuante só aparecem abaixo de 768 px; a película da gaveta é a da biblioteca.
- O tema do MudBlazor acompanha a preferência: `ThemeState` avisa o layout ao salvar em Configurações, e o modo automático segue o sistema (#95). A observação do sistema é feita por `agsTheme.watchSystem`, com `ObserveSystemDarkModeChange` desligado: ligado, a biblioteca trocaria a paleta sozinha e ignoraria o tema escolhido.
- CSS, JS e demais arquivos estáticos saem com `Cache-Control: no-cache`: o navegador revalida a cada carga, e uma atualização da aplicação chega sem limpar o cache.

## Arquivos

| Arquivo | Papel |
| --- | --- |
| `wwwroot/css/tokens.css` | Fonte de verdade para a paleta nos dois temas (`light-dark()`), papéis semânticos, cores institucionais, estados interativos, tipografia, espaçamento, formas, movimento e dimensões. |
| `wwwroot/css/app.css` | Estilos de estrutura e componentes baseados nos tokens. Inclui `.numeric`, classes semânticas de `ValueColor`, foco visível, rolagem e movimento reduzido. |
| `wwwroot/fonts/roboto-flex-latin-variable.woff2` e `roboto-flex-latin-ext-variable.woff2` | Roboto Flex variável (subconjuntos latino e latino estendido), licença SIL OFL 1.1 em `RobotoFlex-LICENSE.txt` ([#171](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/171)). |
| `wwwroot/img/favicon.png` | Favicon e símbolo do menu, login e barra superior móvel, gerado a partir do `logo.png` da raiz (64 × 64). |
| `Components/Layout/MainLayout.razor` | Provedores do MudBlazor e estrutura com barra superior, menu (Drawer/Rail ou gaveta modal), barra inferior mobile, FAB e conteúdo; guarda o estado da gaveta e o tema. |
| `Components/Layout/MobileBottomNav.razor` | Barra inferior fixa Android Material Design 3 no celular (`Início`, `Lançamentos`, `Cartões` e `Planejamento`, [#171](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/171)). |
| `Components/Layout/AppTheme.cs` | `MudTheme` Material Design 3 com os mesmos valores de `tokens.css`. |
| `Components/Layout/ViewportState.cs` e `wwwroot/js/viewport.js` | Informam se a tela está na largura do celular. |
| `Components/HelpTip.razor` | Ajuda com mouse, teclado e toque. |
| `Components/Common/EmptyState.razor`, `LoadingState.razor` e `ConfirmDialog.razor` | Estado vazio, carregamento e confirmação padrão. |
| `Components/Layout/NavMenu.razor` | Árvore de seções (rota, rótulo, ícone), grupos abertos conforme a tela atual e modo recolhido. |
| `Components/Layout/NewEntryMenu.razor` | Botão + Novo. |
| `Components/Entries/EntryDialog.razor` e `TransferDialog.razor` | Janelas de lançamento e de transferência, abertas por `EntryDialogs`. |
| `Components/Common/AppDialogs.cs` | Opções únicas das janelas de formulário. |
| `Components/Common/MoneyField.razor` | Campo de valor em pt-BR com placeholder `0,00`, cursor no fim sem seleção ao focar e teclado numérico no celular ([#176](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/176)). |
| `Components/Common/SubcategoryPicker.razor` | Combobox filtrável de subcategorias (busca sem acentos em pt-BR, navegação por teclado e botão limpar), usado em lançamentos e descrições ([#177](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/177), [#178](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/178)). |
| `Components/Common/MonthPicker.razor`, `StatCard.razor` e `RowActions.razor` | Seletor de mês, card de total e ações por linha. |
| `Components/PageHeader.razor` | Título da página (`<PageTitle>` e `<h1>`), usado por todas as seções. |
| `Components/Cards/*.razor`, `CreditCardView.razor` e `Pages/InvoiceDetail.razor` | Carteira, janelas de cartão e de fatura e detalhe da fatura. |
| `Components/Common/RegistryPage.razor` e `Components/Registries/*.razor` | Padrão das telas de cadastro e suas janelas. |
| `Components/Dashboard/*.razor` | Seções do Dashboard, com `StatCard` e `MonthPicker`. |
| `Components/Accounts/*.razor` | Card da conta e janelas de conta, ajuste de saldo e movimentos. |
| `Components/Pages/*.razor` | Uma página por seção. |

## Como adicionar uma seção ou usar uma cor

- Seção nova: um item em `s_items` de `NavMenu.razor` e uma página com `@page` e `<PageHeader Title="..." />`.
- Cor nova: um token em `tokens.css`; componentes usam `var(--color-...)`. O teste `UiTokensTests` falha se um `.razor` ou `.css` fora de `tokens.css` tiver cor literal.

## Testes

- `LayoutPagesTests` (Web): cada seção mostra o título e destaca só o próprio item; `/` redireciona; favicon declarado; nenhuma referência externa nas páginas e nos CSS; ativos estáticos servidos.
- `MobileLayoutTests` (bUnit): opções de janela, tabelas em cards, cards e menu de Lançamentos, ordenação em seletor e + Novo no celular. O bUnit não mede layout; a verificação visual precisa de navegador.
- `MainLayoutTests` (bUnit): a gaveta começa fechada no celular, abre pelo botão, fecha pelo botão, pela película e ao escolher um item; árvore e grupos, destaque da tela atual, + Novo com quatro opções, modo recolhido lembrado, com nomes acessíveis, tooltip e menu flutuante; provedores presentes; o tema acompanha a preferência e o sistema.
- `CommonComponentsTests` (bUnit): `HelpTip` com teclado, toque e mouse; `EmptyState`; `ConfirmDialog` pelo `IDialogService`, confirmando e cancelando.
- `AppThemeTests`: `AppTheme` e `tokens.css` têm os mesmos valores.
- `CultureTests`: cultura `pt-BR`, `R$ 1.234,56` e `05/01/2027`.
- `UiTokensTests` (arquitetura): sem cores literais fora de `tokens.css`; a paleta documentada está nos tokens.

## Limites conhecidos

- A gaveta depende do circuito Blazor estar conectado; antes disso (primeiros instantes) o botão ainda não responde.
- Login (#36), PWA (#38) e tema claro/automático (#69) estão entregues.
- Carteira visual (#55), arquivamento reversível (#53), pendentes (#57) e dashboard de pendências (#58) estão entregues.

O Dashboard recarrega as seções quando uma janela grava algo, mantendo o mês escolhido, como Lançamentos, Contas e Cartões já faziam ([#122](https://github.com/adnerscarpelini/ags-controle-financeiro/issues/122)).
