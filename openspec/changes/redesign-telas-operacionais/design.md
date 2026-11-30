# Design

## Context

Os componentes `CabecalhoPagina`, `Cartao` e `LinkBotao` existem em `shared/ui` (fase 3a). Cada tela alvo hoje repete `<h1 class="mb-4 text-2xl font-semibold">`, agrupa filtros e tabelas em `div`/`section` soltos e, em relatórios e indicadores, usa links com `underline` ou `px-3 py-1`. Os E2E localizam elementos por role e nome; esta change não altera textos, roles nem rotas. Ver `proposal.md`, DT-50 e a change arquivada `redesign-inicio-base`.

## Goals / Non-Goals

**Goals:** hierarquia e alvos de 44 px uniformes nas telas operacionais e de admin; zero mudança de comportamento.

**Non-Goals:** portal e recuperar senha (fase 4); `app-campo` para `input type=date` e demais controles; nova API; gráficos.

## Decisions

### D1. Migração mecânica, tela a tela
Em cada tela: trocar o `h1` por `<app-cabecalho-pagina titulo="…">` (ação, quando houver, em `[acao]`); envolver cada bloco em `<app-cartao>`, passando `titulo` quando já existir um `h2` equivalente (o `h2` interno é removido para não duplicar). Sem mudar lógica nem sinais. *Alternativa:* layout de página compartilhado — descartada: abstração além do pedido.

### D2. Links de ação viram `LinkBotao`
"Ver controles" usa a variante fantasma (navegação secundária) e "Exportar CSV/Excel" a secundária. O `href` e o atributo `download` permanecem; os `span aria-disabled` de exportação indisponível ganham só o alvo mínimo (`min-h-11`).

### D3. Diálogo de turno
As opções de horário (alternadores com `aria-pressed`), os resultados de paciente e "Trocar" reusam `classesBotao` (variantes primária/secundária e fantasma) em vez de `app-botao`, que não expõe `aria-pressed`; ganham o alvo de 44 px mantendo textos, roles e estado. *Risco:* E2E que clicam nesses botões; os nomes não mudam.

### D4. Tabelas
As tabelas ficam dentro do `Cartao` sem alterar o contêiner de rolagem de `app-tabela` (RNF-05: rola a tabela, não a página).

## Risks / Trade-offs

- [`h1` duplicado ou `h2` repetido ao envolver em `Cartao` com título] → teste de `h1` único por tela e remoção do `h2` próprio.
- [Cartões aninhados deixam a tela pesada] → um cartão por bloco, nunca um dentro do outro; os itens da lista de trabalho mantêm a própria superfície.
- [E2E dependentes de estrutura] → rodar a suíte completa; seletores por role e nome não mudam.
- [Rolagem horizontal em 360 px] → conferir na revisão visual (`design-reviewer`).

## Migration Plan

Sem migração de dados. Rollback: reverter o PR.
