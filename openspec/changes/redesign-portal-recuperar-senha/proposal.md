## Why

As fases 1 a 3b do redesenho (DT-50) cobriram tokens, menu lateral, login interno, início e as telas internas. Restam o **portal do paciente** e o **recuperar senha**, que ainda usam o visual antigo: `h1` próprio (`text-2xl font-semibold`), links com `underline` e botões `rounded-campo … px-4 py-2` com alvo menor que 44 px, e `recuperar-senha`/`redefinir-senha` com um `main` de `shadow` simples, diferente do cartão de `entrar` (fase 2). Esta é a **fase 4**, a última do redesenho: uniformiza o portal e as telas de autenticação (RNF-04, RNF-05, RNF-09).

## What Changes

- **Cartão de autenticação compartilhado** (`app-cartao-autenticacao`, em `shared/ui`): marca "Clínica Médica Futura", `h1` e conteúdo projetado, extraído do `main` de `entrar.ts`. `entrar`, `recuperar-senha` e `redefinir-senha` passam a usá-lo, com o mesmo visual.
- **Portal** (início, meus turnos, marcar, reprogramar, criar conta, completar cadastro, confirmar e-mail): `CabecalhoPagina` no lugar do `h1` próprio, `Cartao` nos blocos (próximo turno, turnos, formulários) e `LinkBotao` nos links de ação ("Marcar um turno", "Meus turnos", "Reprogramar", "Voltar") e nos links de apoio (`underline` → `LinkBotao` fantasma com 44 px).
- **Seletor de horário:** os horários passam a `classesBotao` (44 px), mantendo `aria-pressed`, como na fase 3b.
- **`CabecalhoPagina`** ganha `idTitulo` opcional e o `h1` passa a aceitar foco programático (`tabindex="-1"` e método `focar()`), para preservar o foco do título ao trocar de passo em "Marcar turno" e o `aria-labelledby` das seções do portal.
- **Layout do portal:** cabeçalho com a marca "Clínica Médica Futura" e "Portal do paciente", alinhado aos tokens (sem imagem).
- **Testes:** Vitest com `h1` único por tela, alvos de 44 px e foco do título; os E2E do portal e da recuperação continuam verdes sem mudar textos, roles nem rotas. O TDD §22.9 passa a marcar a fase 4.

Fora desta change: `input type=date` e demais controles para `app-campo` (pendência própria), backend, API, rotas, imagens e ilustrações.

## Capabilities

### New Capabilities
Nenhuma.

### Modified Capabilities
- `identidade-visual`: novo requisito do cartão de autenticação; os requisitos de cabeçalho, link com aparência de botão e cartão passam a abranger o portal e a recuperação de senha, incluindo o foco do título.

## Impact

- Frontend: `shared/ui/{cartao-autenticacao,cabecalho-pagina}.ts`, `features/entrar/entrar.ts`, `features/recuperar-senha/*`, `features/portal/*` (inclui `layout-portal.ts` e `seletor-horario.ts`) e seus specs.
- Backend, banco, API, rotas e dependências: sem mudança.
- Rastreabilidade: RNF-04, RNF-05, RNF-09; DT-46, DT-47, DT-50; TDD §12.3 e §22.9 (fase 4).
