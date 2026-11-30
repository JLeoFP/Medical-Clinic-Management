## 0. Preparação

- [x] 0.1 Procurar em `frontend/e2e/` os seletores frágeis a `Cartao` com título (`getByRole('region')` e `getByRole('heading')` sem nome) e escopá-los ou nomeá-los antes de migrar; verificar com `npx playwright test --list` sem erros de compilação

## 1. Cabeçalho e cartão nas telas de operação

- [x] 1.1 Agenda (`agenda.ts`): `CabecalhoPagina` e filtros/grade em `Cartao`; teste de `h1` único; verificar com Vitest
- [x] 1.2 Cobranças e caixa (`cobrancas.ts`, `caixa.ts`): `CabecalhoPagina`, filtros/tabela em `Cartao` e resumo do fechamento em `Cartao` com `h2`; testes de `h1` único; verificar com Vitest
- [x] 1.3 Relatórios (`relatorios.ts`): `CabecalhoPagina`, filtros e resultado em `Cartao`, "Exportar CSV/Excel" como `LinkBotao` secundário e indisponíveis com `min-h-11`; testes: `href` e `download` preservados, `h1` único; verificar com Vitest

## 2. Controles

- [x] 2.1 `pagina-lista-trabalho.ts` e `consulta-controles.ts`: `CabecalhoPagina` e filtros em `Cartao`; testes de `h1` único; verificar com Vitest
- [x] 2.2 `indicadores-controles.ts`: "Ver controles" como `LinkBotao` fantasma (D2); os indicadores já ficam no `Cartao` do início, sem aninhar; verificar com Vitest

## 3. Administração e diálogo de turno

- [x] 3.1 Médicos (com `agenda-editor.ts`), tipos de atendimento, usuários e parâmetros: `CabecalhoPagina` e formulários/listas em `Cartao`; testes de `h1` único em cada tela; verificar com Vitest
- [x] 3.2 `dialogo-turno.ts`: opções de horário, resultados e "Trocar" com `classesBotao` (D3), mantendo textos e roles; verificar com Vitest

## 4. Verificação final

- [ ] 4.1 Rodar `npm run format:check`, `ng lint`, `ng build` e a suíte Vitest completa; todos verdes
- [ ] 4.2 Reconstruir o compose, rodar os E2E (Playwright) e conferir em 360 px e 1280 px cada tela migrada (revisão do `design-reviewer`); sem rolagem horizontal da página
- [ ] 4.3 Atualizar o TDD §22.9 (fase 3b implementada) e abrir o PR com `.github/pull_request_template.md`
