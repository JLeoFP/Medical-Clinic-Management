## Why

A raiz `/` e qualquer rota desconhecida redirecionam para `/app/inicio`, e um visitante sem sessão cai em `/entrar`, o login do pessoal da clínica, que não oferece "criar conta" (RF-21 é só do paciente). Quem abre o endereço da aplicação não encontra o caminho para se cadastrar. A porta de entrada pública deve ser o portal do paciente, `/portal/entrar`, que já tem "Ainda não tenho conta" (RF-21, RF-24).

## What Changes

- **Raiz e rotas desconhecidas sem sessão** passam a ir para `/portal/entrar` (hoje vão para `/app/inicio` e daí para `/entrar`). **Com sessão**, continuam indo ao início do perfil (`/app/inicio` ou `/portal/inicio`, ou `/portal/completar-cadastro`).
- **`/portal/entrar`** ganha o link "Acesso da clínica" para `/entrar`, para o pessoal interno chegar ao seu login sem digitar o endereço.
- **Sem mudança:** `/entrar` continua sendo o login do pessoal; quem tenta abrir `/app/...` sem sessão continua indo a `/entrar` com `returnUrl`; o "Sair" da área interna e a sessão expirada em `/app` continuam levando a `/entrar`.
- **Testes:** Vitest da função de destino da raiz e do link; E2E de abrir `/` sem sessão.

Fora desta change: remover ou redesenhar `/entrar`, criar conta de pessoal interno, qualquer mudança de backend, API ou regras de autenticação.

## Capabilities

### New Capabilities
Nenhuma.

### Modified Capabilities
- `spa-base`: novo requisito de entrada pela raiz e do link para o acesso da clínica.

## Impact

- Frontend: `app.routes.ts` (redirecionamento da raiz e do `**`), `core/auth/destino.ts`, `features/entrar/entrar.ts` e seus specs; `e2e/login.spec.ts`.
- Documentação: TDD §12.1 (rota de entrada).
- Backend, banco, API e dependências: sem mudança.
- Rastreabilidade: RF-21, RF-24, RF-36; DT-04, DT-47; TDD §12.1.
