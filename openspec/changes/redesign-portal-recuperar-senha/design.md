# Design

## Context

`entrar.ts` (fase 2) monta a marca, o `h1` e o cartão dentro de um `main`; `recuperar-senha.ts` e `redefinir-senha.ts` repetem um `main` com `rounded-campo … shadow` e links `underline`. O portal usa `LayoutPortal` (faixa `marca-700` + `main`) e telas em `<section aria-labelledby="titulo-…">` com `h1` próprio (`id="titulo-…"`); `novo-turno.ts` foca o `h1` (`tabindex="-1"`, `viewChild('titulo')`) ao trocar de passo. `seletor-horario.ts` usa `<button>` com `min-w-20 px-3 py-2`. Os E2E (`portal-conta`, `portal-turnos`) localizam por role e nome. Ver `proposal.md`, DT-50 e as changes arquivadas das fases 3a e 3b.

## Goals / Non-Goals

**Goals:** o portal e as telas de autenticação com a mesma hierarquia, cartões e alvos de 44 px das telas internas; foco do título preservado; nenhuma mudança de texto, role, rota ou API.

**Non-Goals:** `app-campo` para `input type=date`; imagens; novos fluxos; backend.

## Decisions

### D1. `CartaoAutenticacao` extraído de `entrar.ts`
Componente `app-cartao-autenticacao` em `shared/ui` com input `titulo` (renderiza a marca e o único `h1`) e `ng-content`. O `main` e o cartão (`w-[calc(100%-2rem)] max-w-sm rounded-cartao … shadow-cartao`) passam para ele; `entrar`, `recuperar-senha` e `redefinir-senha` o usam. *Alternativa:* copiar o markup nas três telas — descartada: duplicação e divergência (a causa do problema atual).

### D2. Foco e `id` do título em `CabecalhoPagina`
`CabecalhoPagina` ganha `idTitulo` (opcional, vai para o `id` do `h1`), `tabindex="-1"` no `h1` e o método público `focar()`. As telas do portal trocam `<section aria-labelledby>` por `<section [attr.aria-labelledby]>` apontando para o `idTitulo` quando precisarem; `novo-turno` passa a chamar `focar()` (via `viewChild(CabecalhoPagina)`) no lugar de focar o `h1` direto. *Alternativa:* manter o `h1` próprio no portal — descartada: quebraria a uniformidade pedida.

### D3. Cartões no portal, sem aninhar
Um `Cartao` por bloco: próximo turno e atalhos (início), cada turno de "Meus turnos" (a superfície do item vira `Cartao`, sem `Cartao` externo), formulários de conta e de cadastro, passos de "Marcar turno" e "Reprogramar". O `LayoutPortal` não ganha cartão: o `main` continua a coluna única de 360 px (RNF-05).

### D4. Links
Links de ação do portal ("Marcar um turno" primário; "Meus turnos", "Reprogramar", "Voltar" secundários) viram `LinkBotao`. Links de apoio (`Voltar para entrar`, `Já tenho conta`, `Entrar`, `Esqueci minha senha`, `Solicitar novo link`) viram `LinkBotao` fantasma, ou `min-h-11` quando precisarem manter a aparência de link no texto corrido. Textos e destinos intactos.

### D5. Seletor de horário
Os horários usam `classesBotao('primario' | 'secundario')` (como na fase 3b): `app-botao` não expõe `aria-pressed`. O botão mantém `min-w-20` para os horários curtos.

### D6. Layout do portal
O cabeçalho mostra "Clínica Médica Futura" (mesmo estilo da marca do menu) e "Portal do paciente" abaixo, mantendo `bg-marca-700`, "Sair" e o link "Ir para o conteúdo". Sem imagem.

## Risks / Trade-offs

- [Foco do título perdido ao trocar o `h1` em "Marcar turno"] → `focar()` no `CabecalhoPagina` e teste que confirma `document.activeElement` após cada passo.
- [`aria-labelledby` apontando para `id` que não existe] → `idTitulo` obrigatório nas seções que o usam e um teste por tela.
- [E2E do portal por role e nome] → textos e roles intactos; rodar a suíte completa depois de cada grupo de telas. Antes de migrar, procurar seletores frágeis a `region` e `heading` sem nome em `frontend/e2e/`.
- [Cartões aninhados] → um cartão por bloco; os itens de "Meus turnos" são os próprios cartões.
- [Rolagem horizontal a 360 px] → `min-w-0 max-w-full` em `select` largo dentro de `Cartao`; conferir cada tela em 360 px.
- [Ambiente] → Vitest só com `npx ng test --watch=false`; reconstruir `web` e esperar `/entrar` responder 200 antes do Playwright.

## Migration Plan

Sem migração de dados. Rollback: reverter o PR.
