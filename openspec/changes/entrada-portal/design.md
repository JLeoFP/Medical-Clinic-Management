# Design

## Context

`app.routes.ts` termina com `{ path: '', pathMatch: 'full', redirectTo: 'app/inicio' }` e `{ path: '**', redirectTo: 'app/inicio' }`. Sem sessão, `autenticadoGuard` leva `/app/inicio` a `/entrar?returnUrl=…` (`loginDaArea` em `core/auth/destino.ts`). A sessão é restaurada antes das rotas (`provideAppInitializer(() => inject(AuthStore).restaurar())`), então `autenticado()` já vale quando a raiz é resolvida. `destinoInicial(usuario)` devolve o início do perfil. `Entrar` já tem `area()` (`app` ou `portal`) e mostra "Ainda não tenho conta" só no portal. Ver `proposal.md`.

## Goals / Non-Goals

**Goals:** a raiz e as rotas desconhecidas levam o visitante ao portal; o pessoal da clínica continua com `/entrar`.

**Non-Goals:** mudar `/entrar`, o "Sair" da área interna, a sessão expirada em `/app`, o backend ou as regras de autenticação.

## Decisions

### D1. Redirecionamento por função
A raiz e o `**` usam `redirectTo: () => entradaInicial()`, uma função em `core/auth/destino.ts` que, com `inject(AuthStore)`, devolve `destinoInicial(usuario)` se há sessão e `/portal/entrar` se não há. O Angular aceita `redirectTo` como função com contexto de injeção. *Alternativa:* guard na raiz — descartada: mais código para o mesmo efeito. *Alternativa:* manter `redirectTo: 'app/inicio'` e mudar `loginDaArea` — descartada: faria o pessoal que abre `/app/...` ir ao login do paciente.

### D2. Link para o pessoal
`Entrar`, quando `area() === 'portal'`, mostra "Acesso da clínica" (`routerLink="/entrar"`, 44 px, mesmo estilo dos links de apoio). Em `/entrar` não se adiciona link para o portal: o pessoal não o precisa e o pedido era a entrada pública.

### D3. Rotas protegidas inalteradas
`/app/*` sem sessão continua em `/entrar?returnUrl=…`, como o E2E de login e o `sessaoInterceptor` esperam.

## Risks / Trade-offs

- [Pessoal que guardou a raiz como favorito agora cai no portal] → o link "Acesso da clínica" e os favoritos de `/entrar` ou `/app/...` continuam funcionando.
- [Laço de redirecionamento] → `/portal/entrar` é uma rota real e `visitanteGuard` leva quem já tem sessão ao seu início; a função só roda na raiz e no `**`.
- [E2E que abrem `/` e esperam o login interno] → procurar `goto('/')` nos E2E antes de alterar.

## Migration Plan

Sem migração de dados. Rollback: reverter o PR.
