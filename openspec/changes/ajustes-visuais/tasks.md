## 0. Preparação

- [x] 0.1 Listar em `frontend/e2e/` e nos specs Vitest os seletores presos à estrutura de tabela e às rotas do cadastro/confirmação (`tbody tr`, `cdk-row`, `getByRole('row')`, `LayoutPortal`) e registrar os que precisam de ajuste; verificar com `npx playwright test --list` sem erros de compilação

## 1. Componentes compartilhados

- [x] 1.1 Variante `perigo-contorno` em `classesBotao`/`Botao`/`LinkBotao` e par `perigo` sobre `superficie` em `paleta.spec` (D8); testes: classes e contraste ≥ 4,5:1; verificar com Vitest
- [x] 1.2 `DialogoService.confirmar` com `perigoso?: boolean` (botão de confirmação em `perigo`) (D8); testes: com e sem a opção, foco mantido no botão; verificar com Vitest
- [x] 1.3 `CabecalhoPagina` com `h1` `md:text-3xl` e slot de ação à direita, e `Cartao` com `h2` próprio (D4); testes: classes, um único `h1`, `focar()` intacto; verificar com Vitest
- [x] 1.4 `Tabela` empilhada abaixo de `md` por CSS, com `data-label`, papéis ARIA explícitos, contêiner com `tabindex="0"`/`role="region"`/`aria-label` e estado vazio com ícone e `role="status"` (D1 a D3); testes: papéis, `data-label`, vazio sem `table` e sem cabeçalho; verificar com Vitest

## 2. Telas com tabela e ações

- [ ] 2.1 Cobranças, caixa, pacientes, agenda, relatórios, controles/todos e admin/usuários: ajustar o que a nova `Tabela` exigir (ações no fim do cartão, `descricao`), trocar `perigo` por `perigo-contorno` nas linhas ("Desativar", "Estornar", "Cancelar") e `perigoso: true` nas confirmações; testes: ações visíveis e variante; specs de `tbody tr` e `row` verdes; verificar com Vitest
- [ ] 2.2 Filtros da agenda em 360 px (selector sem corte, "Anterior/Hoje/Próximo" em `grid-cols-3`, "Marcar turno" `w-full sm:w-auto`) (D7); testes de classes; verificar com Vitest

## 3. Início, indicadores e portal público

- [ ] 3.1 `ItemNavegacao.grupo` e início com `h1` "Início" `sr-only`, atalhos agrupados e barra com perfil só se diferente do nome (D6); testes: grupos por perfil, `h1` mantido, barra sem repetição; atualizar o spec do início; verificar com Vitest
- [ ] 3.2 `indicadores-controles.ts`: métricas com altura igual e número em destaque, "Ver controles" como `LinkBotao secundario` (D7); testes de estrutura; verificar com Vitest
- [ ] 3.3 `portal.routes.ts` com `/portal/cadastro` e `/portal/confirmar` fora do `LayoutPortal`, `CartaoAutenticacao` com centralização vertical e botão `w-full sm:w-auto` (D5); testes: rotas, `h1` único, link de apoio com 44 px; ajustar `portal.spec`; verificar com Vitest

## 4. Verificação final

- [ ] 4.1 Rodar `npm run format:check`, `ng lint`, `ng build` e a suíte Vitest completa (`npx ng test --watch=false`); todos verdes
- [ ] 4.2 Reconstruir o `web`, esperar `/entrar` responder 200 e rodar os E2E; conferir em 360 px e 1280 px, com capturas, as telas com tabela, o início, o cadastro e a agenda; um `h1` por tela, ações visíveis e sem rolagem horizontal da página
- [ ] 4.3 Atualizar o TDD §22.9 (linha "ajustes visuais") e abrir o PR com `.github/pull_request_template.md`
