# Tasks

> Origem: TDD-001 §12.3 e DT-50 (fase 1 do redesenho). Branch: `feat/redesign-interface`. Fases 2 a 4 serão changes separadas.

## 1. Tokens, fonte e campos

- [ ] 1.1 Substituir os tokens de `frontend/src/styles.css` pelos valores de D1, adicionar `radius-cartao`, `radius-botao` e `shadow-cartao` e a regra de borda de campos de D2; verificar com `ng build` sem erros e `npm run lint`
- [ ] 1.2 Instalar `@fontsource-variable/manrope` e `@fontsource-variable/inter`, importá-las em `styles.css`, definir `--font-titulo` e `--font-sans` e aplicar números tabulares (D3); verificar com `ng build` e que o bundle gerado não referencia domínio externo de fonte (busca no `dist`)
- [ ] 1.3 Criar `shared/ui/paleta.ts` e o teste de contraste (D5) cobrindo os pares da spec e a igualdade com `styles.css`; verificar com a suíte Vitest

## 2. Componentes compartilhados

- [ ] 2.1 Atualizar `Botao` (variante `fantasma`, `min-h-11`, `rounded-botao`) e `Dialogo` (cartão) e estender `ui.spec.ts`: variantes, alvo mínimo, `aria-busy` e `disabled` continuam; verificar com a suíte Vitest
- [ ] 2.2 Atualizar `Aviso` com os tipos `aviso` e `info`, ícone Lucide e fundo suave (D4) e `Campo` com ícone de erro; testes: ícone presente e `aria-hidden`, `role` e anúncio por tipo, `aria-describedby` do `Campo` intacto; verificar com a suíte Vitest
- [ ] 2.3 Atualizar `Tabela` com rolagem horizontal, cabeçalho suave e hover; testes: `aria-label`, `scope="col"`, estado vazio e contêiner rolável; verificar com a suíte Vitest

## 3. Verificação final

- [ ] 3.1 Rodar `npm run format:check`, `ng lint`, `ng build` e a suíte Vitest completa; todos verdes
- [ ] 3.2 Rodar os E2E (Playwright) contra o compose e conferir no navegador, em 360 px e em desktop, uma tela com tabela, um formulário e um aviso (revisão do `design-reviewer`); sem rolagem horizontal da página
- [ ] 3.3 Atualizar o TDD §12.3 com os tokens finais se algum valor mudar, registrar a fase 1 em §22 e abrir o PR de `feat/redesign-interface` com `.github/pull_request_template.md`
