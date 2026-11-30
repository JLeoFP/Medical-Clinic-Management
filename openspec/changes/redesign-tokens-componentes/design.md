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
`fundo #f5f8f6`, `superficie #ffffff`, `texto #14211b`, `texto-suave #4b5a52`, `borda #c9d3ce` (decorativa), `borda-campo #7b8a82`, `menu #1e2623`, `menu-texto #e8eeea`, `menu-suave #aab5af`, `marca-50 #ecf7f0`, `marca-300 #4ade80`, `marca-600 #15803d`, `marca-700 #166534`, `perigo #b42318` / `perigo-fundo #fdecea`, `sucesso #166534` / `sucesso-fundo #e6f4ea`, `aviso #7a4f00` / `aviso-fundo #fff4d6`; `radius-campo 0.5rem` (mantido), `radius-cartao 1rem`, `radius-botao 0.75rem`, `shadow-cartao` suave. Valores e contrastes vêm da auditoria do `design-reviewer`; o teste de D5 os fixa.
*Alternativa:* manter o azul e só ajustar bordas — descartada, contradiz as referências e DT-50.

### D2. Borda de campos sem editar templates
Uma regra CSS **fora de camadas** em `styles.css` aplica `border-color: var(--color-borda-campo)` a `input` (exceto checkbox e radio), `select` e `textarea`; CSS sem camada vence as utilidades do Tailwind (`border-borda`), então os ~100 usos continuam e só os campos mudam. `borda` fica para divisores e cartões.
*Alternativa:* trocar `border-borda` por `border-borda-campo` em cada template — mais invasiva e com risco de esquecer um campo.

### D3. Fonte local
Dependência `@fontsource-variable/inter` importada em `styles.css`; os arquivos entram no bundle e saem da mesma origem (compatível com CloudFront, DT-41). Fonte variável `Inter Variable` na pilha `--font-sans`.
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
- [Fonte adiciona peso ao bundle] → importar só o subconjunto latino e medir o build.
- [Mudança de cor quebra testes que dependam de classe] → a auditoria não achou nenhum; rodar Vitest e E2E completos.
- [Verde de acento e de sucesso parecidos] → ícone e borda esquerda no `Aviso`; verde sólido só em ações.

## Migration Plan

Sem migração de dados. Rollback: reverter o PR. As fases 2 a 4 consomem os tokens novos (`menu*`, `radius-cartao`, `shadow-cartao`).
