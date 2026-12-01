## 1. Início do paciente

- [x] 1.1 Em `inicio-portal.ts`, adicionar os sinais `carregando` e `erro`, o `app-aviso` de erro, o estado "Carregando seus turnos…" com `role="status"` e o texto "Você não tem turnos agendados." só sem erro e sem carregar, com os atalhos fora dos `@if` (D1, D2); testes no bloco `InicioPortal` de `portal-turnos.spec.ts`: carregando (promessa controlada: texto de carregando, sem "Você não tem turnos"), erro (500 HTTP real com `HttpTestingController`: aviso com `role="alert"`, sem "Você não tem turnos" e com os dois atalhos), e os casos atuais (com turno, sem turnos) continuam passando; verificar com `npx ng test --watch=false --include src/app/features/portal/portal-turnos.spec.ts`
- [x] 1.2 Trocar o título por `computed` com o primeiro nome (D3); testes: "Maria Aparecida" → `Olá, Maria`, espaços extras, nome vazio e ausente → `Olá` (nunca "undefined"); verificar com Vitest

## 2. E2E

- [x] 2.1 Atualizar `e2e/portal-conta.spec.ts` para esperar o título "Olá, Bruno" nos dois pontos (D4) e adicionar em `e2e/portal-turnos.spec.ts`, dentro do fluxo que já chega ao início, o cenário "API-33 falha": interceptar a rota de turnos do portal com 500 e verificar o aviso, a ausência de "Você não tem turnos agendados." e os atalhos; verificar com `npx playwright test e2e/portal-conta.spec.ts e2e/portal-turnos.spec.ts`

## 3. Verificação final

- [x] 3.1 Rodar `npm run format:check`, `ng lint`, `ng build`, a suíte Vitest completa e `docker compose up -d --build web` seguido dos E2E de `portal-conta`, `portal-turnos` e `acessibilidade`; todos verdes; abrir o PR com `.github/pull_request_template.md`
