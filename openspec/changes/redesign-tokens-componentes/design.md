# Design

## Context

`frontend/src/styles.css` concentra os tokens `@theme` (Tailwind 4, DT-46) e as telas usam só classes por token (`border-borda` ×102, `rounded-campo` ×107, `bg-marca-600`…), sem cores cruas. `shared/ui` tem `Botao`, `Aviso`, `Campo`, `Tabela` e `Diálogo` com testes em `ui.spec.ts`. Nenhum teste Vitest ou E2E seleciona por classe CSS, só por roles, rótulos e textos. Inter está declarada em `--font-sans`, mas não é carregada. Ver `proposal.md` e DT-50 (TDD §12.3) para motivação e paleta.

## Goals / Non-Goals

**Goals:**
- Trocar a paleta sem editar templates de telas; manter os nomes de token existentes.
- Contraste AA verificável por teste.
- Componentes compartilhados prontos para as fases 2 a 4.

**Non-Goals:** sidebar, login, início e telas (fases seguintes); modo escuro; logo e fotos; nova biblioteca de UI.

## Decisions

### D1. Valores dos tokens
`fundo #f6f9fb`, `superficie #ffffff`, `texto #10222e`, `texto-suave #4a5d69`, `borda #cbd8de` (decorativa), `borda-campo #7a8f99`, `menu #12303c`, `menu-texto #e6f0f3`, `menu-suave #a9bfc8`, `marca-50 #e8f4f6`, `marca-300 #5cc2d1`, `marca-600 #0e6b7a`, `marca-700 #0a5461`, `perigo #b42318` / `perigo-fundo #fdecea`, `sucesso #166534` / `sucesso-fundo #e6f4ea`, `aviso #7a4f00` / `aviso-fundo #fff4d6`; `radius-campo 0.5rem` (mantido), `radius-cartao 1rem`, `radius-botao 0.75rem`, `shadow-cartao` suave. Paleta escolhida pelo usuário (direção A, teal clínico) em 2026-11-30; as referências visuais orientam o layout, não o matiz. Contrastes calculados (WCAG): texto/fundo 15,4; texto-suave/superfície 6,9; branco/marca-600 6,2; marca-600/fundo 5,8; marca-700/marca-50 7,6; menu-texto/menu 12,0; menu-suave/menu 7,3; marca-300/menu 6,7; perigo/fundo 5,8; sucesso/fundo 6,3; aviso/fundo 6,5; borda-campo/branco 3,4. O teste de D5 os fixa.
*Alternativa:* manter o azul e só ajustar bordas — descartada, contradiz as referências e DT-50.

### D2. Borda de campos sem editar templates
Uma regra CSS **fora de camadas** em `styles.css` aplica `border-color: var(--color-borda-campo)` a `input` (exceto checkbox e radio), `select` e `textarea`; CSS sem camada vence as utilidades do Tailwind (`border-borda`), então os ~100 usos continuam e só os campos mudam. `borda` fica para divisores e cartões.
*Alternativa:* trocar `border-borda` por `border-borda-campo` em cada template — mais invasiva e com risco de esquecer um campo.

### D3. Fonte local
Dependências `@fontsource-variable/manrope` (títulos `h1`–`h3`) e `@fontsource-variable/inter` (corpo e formulários) importadas em `styles.css`; os arquivos entram no bundle e saem da mesma origem (compatível com CloudFront, DT-41). Tokens `--font-titulo` (Manrope) e `--font-sans` (Inter), ambos com `system-ui` como alternativa; `font-variant-numeric: tabular-nums` aplicado a células de tabela e valores monetários. Corpo e campos com no mínimo 16 px.
*Alternativa:* Google Fonts — descartada por terceiros e privacidade (RNF-01).

### D4. Componentes
- `Botao`: variantes `primario`, `secundario`, `perigo` (cores por token) e nova `fantasma`; `min-h-11`; `rounded-botao`; a API de inputs é a mesma (variante nova é aditiva).
- `Aviso`: input `tipo` ganha `aviso` e `info`; ícone Lucide por tipo (`aria-hidden`), fundo `*-fundo`, borda esquerda de 4 px; `role` e anúncio como hoje (`erro` → `alert`/assertive, demais → `status`/polite).
- `Campo`: ícone antes da mensagem de erro; sem mudar `for` nem `aria-describedby`.
- `Tabela`: contêiner `overflow-x-auto`, cabeçalho em `marca-50`, hover de linha, `rounded-cartao` com borda.
- `Diálogo`: `rounded-cartao` e `shadow-cartao`.

### D5. Teste de contraste
Teste Vitest que calcula a razão de contraste WCAG dos pares listados na spec a partir de `shared/ui/paleta.ts` (espelho tipado dos tokens) e confere que `styles.css` contém os mesmos valores hex; falha se divergirem.

## Risks / Trade-offs

- [Regra fora de camadas pode surpreender estilos futuros de campo] → comentar a razão no CSS.
- [Duas fontes aumentam o bundle] → importar só o subconjunto latino de cada uma e medir o build.
- [Mudança de cor quebra testes que dependam de classe] → a auditoria não achou nenhum; rodar Vitest e E2E completos.
- [Acento teal e estados semânticos confundíveis] → `sucesso` é verde, `perigo` vermelho e `aviso` âmbar, sempre com ícone e texto; o teal fica só em ações e item ativo.

## Migration Plan

Sem migração de dados. Rollback: reverter o PR. As fases 2 a 4 consomem os tokens novos (`menu*`, `radius-cartao`, `shadow-cartao`).
