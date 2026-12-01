## 1. Autorização

- [x] 1.1 Teste de integração da matriz: varre `/api/v1` e confere 401 sem sessão, 403 por perfil ❌ e não 401/403 por perfil ✅, e falha para rota sem policy nem `AllowAnonymous` (D1); testes: tabela completa de §13.2 e piso mínimo de rotas; verificar com `dotnet test` do projeto de integração
- [x] 1.2 Spec Vitest que compara `NAVEGACAO[].perfis` com a matriz (D2); testes: um caso por área; verificar com `npx ng test --watch=false`

## 2. Auditoria

- [x] 2.1 Teste de cobertura das entidades auditadas do §13.4 e teste de `Criacao` de turno com usuário e `correlation_id` (D3); verificar com `dotnet test`
- [x] 2.2 Estorno de cobrança grava `Estorno` (interceptor classifica a alteração de `Cobranca` com `estornada_em`) e leitura de prontuário grava `Leitura` com `paciente_id` (D3); testes de integração; verificar com `dotnet test`

## 3. Cabeçalhos de segurança

- [x] 3.1 `CabecalhosSegurancaMiddleware` com os três cabeçalhos em toda resposta e `Cache-Control: no-store` em `/api` (D4); testes: sucesso e erros 401/403/404/422; verificar com `dotnet test`
- [x] 3.2 `frontend/csp.json`, aplicação em `angular.json` (`serve.options.headers`) e E2E que navega pelas telas principais e exige zero `securitypolicyviolation` (D5); tratar o `<script>` inline medindo e, se preciso, `autoCsp`; verificar com `ng build` e `npx playwright test`

## 4. Acessibilidade e usabilidade

- [x] 4.1 `@axe-core/playwright` como devDependency e E2E que falha em violações `serious`/`critical` nas telas principais; corrigir a marcação apontada (D6); verificar com `npx playwright test`
- [x] 4.2 E2E de RNF-04: marcar turno em ≤ 3 telas a partir do início e controles a 1 clique (D6); verificar com `npx playwright test`

## 5. Seed de demonstração

- [x] 5.1 `SeedDemonstracao` com `--seed-demo` (D7): usuários, pacientes (com e sem portal), turnos, controles, cobranças e caixa fechado em todos os status, idempotente, `DEMO_SENHA` obrigatória, falha sem esquema; testes de integração: dados, status presentes, segunda execução sem duplicar, sem esquema; verificar com `dotnet test`
- [x] 5.2 `docs/demonstracao.md` com o roteiro (D8) e conferência de que cada passo encontra os dados do seed rodando o seed no compose local

## 6. Verificação final

- [x] 6.1 Rodar `dotnet build`, `dotnet test`, `npm run format:check`, `ng lint`, `ng build` e a suíte Vitest completa; todos verdes
- [x] 6.2 Reconstruir o `web` e a `api`, esperar `/entrar` responder 200, rodar todos os E2E e conferir o seed no compose local; registrar evidências
- [x] 6.3 Atualizar TDD §13.5 e §22.6 (estado da Fase 4a) e abrir o PR com `.github/pull_request_template.md`
