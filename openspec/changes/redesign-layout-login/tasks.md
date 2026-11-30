## 1. Layout da área interna

- [ ] 1.1 Adicionar o campo `icone` a `ItemNavegacao` e `NAVEGACAO` (D3) e testar `NAVEGACAO`: todo item tem ícone e rota única; verificar com a suíte Vitest
- [ ] 1.2 Reescrever `layout-app.ts` com menu lateral escuro, marca, item ativo com `aria-current` e "Sair" no rodapé (D4, D5); testes: itens por perfil, `aria-current` na rota atual, ícones `aria-hidden`; verificar com Vitest
- [ ] 1.3 Implementar a barra superior (nome e perfil) e a gaveta abaixo de 768 px: botão "Menu" com `aria-expanded`, Esc, clique no fundo e navegação fecham, foco volta ao botão, `inert` quando fechada (D1, D2); testes dessas interações; verificar com Vitest

## 2. Login

- [ ] 2.1 Redesenhar o template de `entrar.ts` e atualizar o título de `index.html` (D6), mantendo formulário e destino; estender `entrar.spec.ts` (aviso de 401 com ícone e `role="alert"`, e-mail mantido, rótulos intactos); verificar com Vitest

## 3. Verificação final

- [ ] 3.1 Rodar `npm run format:check`, `ng lint`, `ng build` e a suíte Vitest completa; todos verdes
- [ ] 3.2 Reconstruir o compose, rodar os E2E (Playwright) e conferir no navegador, em 360 px e 1280 px, o layout interno (menu e gaveta) e o login (revisão do `design-reviewer`); sem rolagem horizontal da página
- [ ] 3.3 Atualizar o TDD §22.9 (fase 2 implementada) e abrir o PR de `feat/redesign-sidebar-login` com `.github/pull_request_template.md`
