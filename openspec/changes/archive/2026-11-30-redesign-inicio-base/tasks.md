## 1. Componentes compartilhados

- [x] 1.1 Extrair `classesBotao(variante)` de `Botao` e criar `LinkBotao` (`a[appLinkBotao]`) com as variantes `primario`, `secundario` e `fantasma`; testes: classes, `min-h-11`, papel `link` e destino preservados; verificar com a suíte Vitest
- [x] 1.2 Criar `CabecalhoPagina` (`h1`, subtítulo e slot `[acao]`) e `Cartao` (superfície e `h2` com `aria-labelledby`); testes: único `h1`, região rotulada, slot da ação; verificar com Vitest

## 2. Início

- [x] 2.1 Adicionar `descricao` a `ItemNavegacao`/`NAVEGACAO` (D1) e testar que todo item a tem; verificar com Vitest
- [x] 2.2 Reescrever `inicio.ts` com banner de boas-vindas (D2), atalhos em cartões por perfil e os blocos de turnos, indicadores e lista de trabalho em `Cartao`; testes: saudação com o nome, atalhos da Recepção sem Usuários nem Relatórios, ícones `aria-hidden`, blocos por perfil; verificar com Vitest

## 3. Adoção piloto

- [x] 3.1 Adotar `CabecalhoPagina` e `LinkBotao` em `buscar-pacientes`, `ficha-paciente`, `paciente-form` e `prontuario` (D5), sem mudar textos, rotas nem roles; testes existentes verdes e um teste de `h1` único em `buscar-pacientes`; verificar com Vitest
- [x] 3.2 Escopar os `getByRole('link', …)` dos E2E ao `navigation "Principal"` (D4); verificar com `npx playwright test --list` sem erros de compilação

## 4. Verificação final

- [x] 4.1 Rodar `npm run format:check`, `ng lint`, `ng build` e a suíte Vitest completa; todos verdes
- [x] 4.2 Reconstruir o compose, rodar os E2E (Playwright) e conferir no navegador, em 360 px e 1280 px, o início de cada perfil e as telas de pacientes (revisão do `design-reviewer`); sem rolagem horizontal da página
- [x] 4.3 Atualizar o TDD §22.9 (fase 3a implementada) e abrir o PR de `feat/redesign-inicio-telas` com `.github/pull_request_template.md`
