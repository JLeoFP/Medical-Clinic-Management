## 1. Entrada pela raiz

- [x] 1.1 Criar `entradaInicial()` em `core/auth/destino.ts` (início do perfil com sessão; `/portal/entrar` sem sessão) e usá-la em `redirectTo` da raiz e do `**` em `app.routes.ts` (D1); testes de unidade: visitante → `/portal/entrar`, interno → `/app/inicio`, paciente → `/portal/inicio`, cadastro pendente → `/portal/completar-cadastro`; verificar com `npx ng test --watch=false`
- [x] 1.2 Mostrar "Acesso da clínica" em `Entrar` quando `area() === 'portal'`, com alvo de 44 px (D2); testes: o link existe e aponta a `/entrar` em `/portal/entrar` e não aparece em `/entrar`; verificar com Vitest

## 2. E2E

- [x] 2.1 Procurar `goto('/')` e esperas do login interno em `frontend/e2e/` e ajustar; adicionar o cenário "visitante abre `/` e vê `/portal/entrar` com 'Ainda não tenho conta'" e "Acesso da clínica leva a `/entrar`" (D3: `/app/inicio` sem sessão continua em `/entrar`); verificar com `npx playwright test`

## 3. Verificação final

- [x] 3.1 Rodar `npm run format:check`, `ng lint`, `ng build` e a suíte Vitest completa; reconstruir o `web`, esperar `/entrar` responder 200 e rodar os E2E; todos verdes
- [ ] 3.2 Atualizar o TDD §12.1 (entrada pela raiz) e abrir o PR com `.github/pull_request_template.md`
