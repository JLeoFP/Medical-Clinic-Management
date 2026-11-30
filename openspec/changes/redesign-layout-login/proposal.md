## Why

Com os tokens e componentes da fase 1 (DT-50) já no ar, a área interna ainda usa cabeçalho azul com navegação horizontal e o login é um cartão simples, longe das referências visuais (`docs/desing/referencias/`). A navegação horizontal com 11 itens quebra em várias linhas e não escala; um menu lateral escuro, com ícones, dá hierarquia e libera o topo para o usuário logado. Esta é a **fase 2** do redesenho (RNF-04, RNF-05, RNF-09).

## What Changes

- **Layout da área interna (`/app`)** com menu lateral escuro (`menu`, `menu-texto`, `menu-suave`; item ativo com `marca-600` e indicador `marca-300`), marca "Clínica Médica Futura" no topo, ícone Lucide por item e botão "Sair" no rodapé do menu.
- **Barra superior** com o nome e o perfil do usuário; sem navegação horizontal.
- **Responsivo:** a partir de 768 px o menu é fixo; abaixo disso vira gaveta aberta por um botão "Menu" (`aria-expanded`), fecha com Esc, ao navegar ou ao tocar fora, e devolve o foco ao botão.
- **Login (`/entrar` e `/portal/entrar`)** redesenhado: cartão com a marca, título em Manrope, campos com a borda de contraste, aviso com ícone e links de apoio; sem mudar o formulário, as validações nem o destino pós-login.
- **Testes:** Vitest do layout (itens por perfil, item ativo, gaveta e foco) e do login; os E2E existentes continuam verdes com os mesmos rótulos e roles (`link`, `button "Sair"`, `button "Entrar"`).

Fora desta change: tela de início, telas operacionais, portal (`LayoutPortal`), recuperar senha, logo em imagem, fotos e modo escuro (fases 3 e 4).

## Capabilities

### New Capabilities
<!-- Nenhuma. -->

### Modified Capabilities
- `spa-base`: o layout de `/app` passa a ter menu lateral e barra superior com o usuário, e o login ganha a identidade visual, mantendo o comportamento de autenticação e navegação.
- `identidade-visual`: ganha requisitos de menu lateral escuro com marca e de gaveta em telas estreitas.

## Impact

- Frontend: `core/layout/layout-app.ts` (e `ItemNavegacao`/`NAVEGACAO`, que ganham ícone), `features/entrar/entrar.ts`, specs correspondentes e `index.html` (título).
- Dependências: nenhuma nova (Lucide e CDK já existem, DT-46).
- Backend, banco, API e rotas: sem mudança.
- Rastreabilidade: RNF-04, RNF-05, RNF-09, RF-21, RF-36; DT-46, DT-50; TDD §12.3 e §22.9.
