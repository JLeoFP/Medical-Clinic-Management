# Design

## Context

O `design-reviewer` avaliou a aplicação em execução (relatório desta sessão). Verificação no código:

- **Confirmado:** `Tabela` usa `div.overflow-x-auto` com `table` de largura natural (ações escondidas em 360 px, sem `tabindex`); `CabecalhoPagina` usa `text-2xl` em qualquer largura; `/portal/cadastro` e `/portal/confirmar` são filhos de `LayoutPortal` (faixa + `main`), enquanto login e recuperação usam `CartaoAutenticacao`; o início tem `CabecalhoPagina titulo="Início"` seguido do banner "Olá, …"; "Desativar", "Estornar", "Cancelar" e "Cancelar turno" usam `app-botao variante="perigo"` (preenchimento) nas linhas.
- **Não confirmado como defeito de código:** "Administrador / Administrador" na barra vem do seed (`Nome = "Administrador"`) e do rótulo do perfil; o menu lateral já é `md:sticky md:top-0 md:h-screen`.
- **Dependências de teste:** `agenda.spec`, `controles.spec` e `relatorios.spec` leem `tbody`/`tr`/`cdk-row`; os E2E de cobranças e controles localizam por `getByRole('row', { name })`; `login.spec` exige o heading "Início".
- `DialogoService.confirmar` usa botão primário na confirmação; `paleta.spec` valida pares de contraste, entre eles `perigo`/`perigo-fundo`.

## Goals / Non-Goals

**Goals:** nenhuma ação escondida em 360 px; hierarquia e telas públicas coerentes; destrutivo sem excesso de ênfase; nada muda em API, rotas, textos de ação ou roles.

**Non-Goals:** os 8 itens menores do relatório; portal com sessão; novos componentes de gráfico; backend.

## Decisions

### D1. Tabela empilhada só por CSS, mesma árvore de DOM
Abaixo de `md`, `tr`, `td` e `thead` recebem `max-md:` (`display:block`; `thead` oculto visualmente com `sr-only`; cada `td` mostra o rótulo com `before:content-[attr(data-label)]`, o valor à direita e as ações no fim). A árvore continua sendo a de `<table>`, então `tbody tr`, `cdk-row` e `getByRole('row')` seguem válidos. Como `display:block` pode retirar a semântica de tabela em alguns navegadores, os elementos recebem `role="table|rowgroup|row|columnheader|cell"` explícitos. O `td` ganha `[attr.data-label]="c.titulo"` (coluna "Ações" com rótulo próprio). *Alternativa:* renderizar duas árvores (tabela e lista) — descartada: duplica o conteúdo, os testes e o risco de divergência.

### D2. Rede de segurança de teclado
O contêiner de rolagem ganha `tabindex="0"`, `role="region"` e `aria-label` com a `descricao` da tabela; em `md`+ ele continua rolando para tabelas realmente largas (relatórios).

### D3. Estado vazio
`Tabela`, com `linhas().length === 0`, não renderiza a `table`; mostra um bloco com ícone `LucideInbox` (`aria-hidden`) e a frase atual ("Nenhum registro encontrado."), com `role="status"`. Texto mantido, para os testes existentes.

### D4. Cabeçalho
`CabecalhoPagina`: `h1` com `text-2xl md:text-3xl`; o slot `[acao]` fica em `flex flex-wrap items-center justify-between gap-3` à direita do título (embaixo em 360 px). O `Cartao` com título passa o `h2` para `text-lg font-semibold`, fora do tamanho do `h1` em qualquer largura. Mantém `[textContent]` no `h1` (Prettier).

### D5. Cadastro e confirmação no cartão de autenticação
`cadastro` e `confirmar` saem do `LayoutPortal` e viram rotas de topo (`/portal/cadastro`, `/portal/confirmar`) com `CartaoAutenticacao`; as URLs não mudam. `completar-cadastro` e as telas com sessão ficam no `LayoutPortal`. O `CartaoAutenticacao` ganha centralização vertical em telas altas (`min-h-dvh` com `grid place-items-center`) e o botão de envio com `w-full sm:w-auto`. O link "Voltar para entrar" usa o estilo de apoio de 44 px já usado nas demais.

### D6. Início
O `h1` "Início" vira `sr-only` (o heading continua para E2E e leitores de tela); o banner passa a ser o título visível. `ItemNavegacao` ganha `grupo: 'operacao' | 'administracao'` (obrigatório, com teste); o início renderiza uma lista por grupo com `h2` ("Operação", "Administração") só quando houver itens nos dois. A barra superior mostra `perfil()` só se `perfil() !== nome`.

### D7. Indicadores e agenda
Indicadores: `dl` em grade `items-stretch`, cada métrica com `flex flex-col`, número em `font-titulo text-3xl` e rótulo abaixo, altura igual; "Ver controles" como `LinkBotao secundario`. Agenda: selector com `min-w-0 max-w-full` e `truncate` visual, os três botões de navegação em um `grid grid-cols-3` e "Marcar turno" com `w-full sm:w-auto`.

### D8. Destrutivo contornado
`classesBotao` ganha a variante `perigo-contorno` (`border border-perigo bg-superficie text-perigo hover:bg-perigo-fundo`). As linhas e os cartões passam de `perigo` a `perigo-contorno`. `DialogoService.confirmar` ganha `perigoso?: boolean`: com ele, o botão de confirmação usa `perigo`. As confirmações de "Cancelar turno" (agenda e portal) e "Desativar" usam `perigoso: true`. `paleta.spec` ganha o par `perigo` sobre `superficie` (mínimo 4,5:1). Os botões de submit dos diálogos (`Estornar`, `Confirmar cancelamento`) continuam `perigo`.

## Risks / Trade-offs

- [Tabela como `display:block` perde semântica] → papéis ARIA explícitos (D1) e teste dos papéis.
- [Testes e E2E presos a `tbody tr` e `row`] → o DOM não muda (D1); rodar a suíte completa depois de cada grupo de telas.
- [Rótulo repetido em cada cartão aumenta a altura] → só abaixo de `md`; aceitável em lista curta; relatórios longos continuam legíveis.
- [Contraste do botão contornado] → `perigo` (#b42318) sobre branco passa de 4,5:1; coberto por `paleta.spec`.
- [Cadastro fora do `LayoutPortal` muda o skip-link e o `main`] → `CartaoAutenticacao` já tem `main`; teste de `h1` único e do link de apoio.
- [`h1` oculto no início] → o heading continua acessível (`sr-only`); `login.spec` segue válido.
- [Foco do diálogo] → a opção `perigoso` só troca a classe do botão; testes do `DialogoService` mantêm o foco no botão de confirmação.
- [Ambiente] → Vitest só com `npx ng test --watch=false`; reconstruir o `web` e esperar `/entrar` responder 200 antes do Playwright; `Cartao` sem aninhar; scripts Python longos em arquivo.

## Migration Plan

Sem migração de dados. Rollback: reverter o PR.
