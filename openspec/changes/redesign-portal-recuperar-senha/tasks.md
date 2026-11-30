## 0. Preparação

- [ ] 0.1 Procurar em `frontend/e2e/` os seletores frágeis a `Cartao`/`CabecalhoPagina` nas telas do portal e de recuperação (`getByRole('region')`, `getByRole('heading')` sem nome, `#titulo-*`) e escopá-los ou nomeá-los antes de migrar; verificar com `npx playwright test --list` sem erros de compilação

## 1. Componentes compartilhados

- [ ] 1.1 `CabecalhoPagina`: `idTitulo` opcional, `tabindex="-1"` no `h1` e método `focar()` (D2); testes: `id` aplicado, `focar()` leva o foco ao `h1`, `h1` único; verificar com Vitest
- [ ] 1.2 Criar `CartaoAutenticacao` (`app-cartao-autenticacao`: marca, `h1` por `titulo`, `ng-content`) e adotá-lo em `entrar.ts` sem mudar o visual nem os textos (D1); testes: marca e `h1` único, `entrar` e `/portal/entrar` com os títulos de antes; verificar com Vitest

## 2. Recuperar senha

- [ ] 2.1 `recuperar-senha.ts` e `redefinir-senha.ts` em `CartaoAutenticacao`, links de apoio com 44 px (D4); testes: `h1` único, links com `min-h-11`, os fluxos existentes verdes; verificar com Vitest

## 3. Portal

- [ ] 3.1 `layout-portal.ts` com a marca e "Portal do paciente" (D6); teste de unidade do cabeçalho; verificar com Vitest
- [ ] 3.2 `inicio-portal.ts` e `meus-turnos.ts`: `CabecalhoPagina`, `Cartao` (próximo turno; um por turno, sem aninhar) e `LinkBotao` ("Marcar um turno", "Meus turnos", "Reprogramar"); testes de `h1` único e alvos de 44 px; verificar com Vitest
- [ ] 3.3 `novo-turno.ts`, `reprogramar-turno.ts` e `seletor-horario.ts`: `CabecalhoPagina` com `idTitulo` e foco por `focar()` em "Marcar turno", `Cartao` nos passos, `LinkBotao` em "Voltar" e horários com `classesBotao` mantendo `aria-pressed` (D2, D5); testes: foco no título a cada passo, `aria-pressed`, `min-h-11`; verificar com Vitest
- [ ] 3.4 `cadastro-portal.ts`, `completar-cadastro.ts` e `confirmar-portal.ts`: `CabecalhoPagina`, `Cartao` nos formulários e links de apoio com 44 px; testes de `h1` único e dos links; verificar com Vitest

## 4. Verificação final

- [ ] 4.1 Rodar `npm run format:check`, `ng lint`, `ng build` e a suíte Vitest completa (`npx ng test --watch=false`); todos verdes
- [ ] 4.2 Reconstruir o `web` do compose, esperar `/entrar` responder 200, rodar os E2E (Playwright) e conferir em 360 px e 1280 px cada tela migrada, incluindo `/entrar`, `/portal/entrar`, `/recuperar-senha` e `/redefinir-senha`; um `h1` por tela e sem rolagem horizontal da página
- [ ] 4.3 Atualizar o TDD §22.9 (fase 4 implementada) e abrir o PR com `.github/pull_request_template.md`
