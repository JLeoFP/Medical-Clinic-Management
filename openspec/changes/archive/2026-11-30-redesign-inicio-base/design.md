# Design

## Context

`features/inicio/inicio.ts` mostra `h1`, os turnos do Médico, `IndicadoresControlesBloco` e `ListaTrabalho`. Os rótulos e rotas do menu vêm de `NAVEGACAO` (`core/layout/layout-app.ts`, com `icone` desde a fase 2). `shared/ui` tem `Botao`, `Aviso`, `Campo`, `Tabela`, `Dialogo`, `Paginacao`. As telas de pacientes e prontuário usam links com `underline` e `<a class="rounded-campo border …">` (40 px). Os E2E localizam o menu por `getByRole('link', { name })` sem escopo; com atalhos no início, os mesmos nomes aparecem duas vezes e o modo estrito do Playwright falha. Ver `proposal.md` e DT-50.

## Goals / Non-Goals

**Goals:**
- Início fiel às referências (boas-vindas e atalhos) usando só tokens.
- Três componentes compartilhados reutilizáveis na fase 3b.
- Provar os componentes em pacientes e prontuário sem mudar comportamento.

**Non-Goals:** demais telas (3b), imagens e ilustrações, notificações, menu do usuário, mudança de API ou rotas.

## Decisions

### D1. Atalhos derivados de `NAVEGACAO`
`ItemNavegacao` ganha o campo opcional `descricao` (frase curta); o início filtra `NAVEGACAO` pelos perfis do usuário (mesma regra do menu), exclui o próprio "Início" e renderiza um cartão por item. Uma única fonte evita divergência entre menu e atalhos. *Alternativa:* lista própria do início por perfil — descartada: duplicaria rotas e perfis.

### D2. Banner sem imagem
Cartão com `bg-marca-50`, degradê para `superficie` e acento de 4 px em `marca-600` abaixo da saudação; título em Manrope. Saudação neutra: "Olá, <nome>" (sem inferir gênero), seguida de uma frase fixa da clínica. *Alternativa:* ilustração SVG — descartada pelo usuário (sem assets, DT-50).

### D3. Componentes novos
- `CabecalhoPagina` (`app-cabecalho-pagina`): inputs `titulo` (obrigatório) e `subtitulo`; `ng-content` com `select="[acao]"` para a ação; renderiza o único `h1`.
- `Cartao` (`app-cartao`): host com `display: block` e classes de superfície; input opcional `titulo` que gera `h2` com `aria-labelledby` na região.
- `LinkBotao` (`a[appLinkBotao]`): diretiva sobre `<a routerLink>`, com o input `variante` (`primario`, `secundario`, `fantasma`) e as mesmas classes de `Botao`, extraídas para uma função compartilhada (`classesBotao(variante)`) usada pelos dois, para as cores não divergirem. *Alternativa:* `Botao` com `href` — descartada: `Botao` envolve um `<button>` e não pode virar âncora.

### D4. Testes de E2E escopados ao menu
Os E2E passam a localizar o menu por `page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name })`, por meio de um auxiliar compartilhado em `e2e/` quando houver repetição. Rótulos e roles não mudam. *Alternativa:* nomes acessíveis distintos nos atalhos (`aria-label`) — descartada: o filtro por substring do Playwright ainda casaria e o rótulo visível passaria a divergir do nome acessível.

### D5. Adoção piloto
`buscar-pacientes` (cabeçalho + "Novo paciente" + "Abrir ficha de …" como `LinkBotao fantasma`), `ficha-paciente` ("Voltar à busca", links de prontuário), `paciente-form` ("Cancelar") e `prontuario` ("Voltar à ficha"). Textos, rotas e roles permanecem.

## Risks / Trade-offs

- [E2E ambíguos com atalhos e menu] → D4; rodar a suíte completa.
- [`h1` duplicado se o início e o cabeçalho coexistirem] → só `CabecalhoPagina` emite `h1`; teste de um único `h1` por tela adotante.
- [Cartões muito altos em 360 px] → uma coluna, descrição curta, sem rolagem horizontal; conferir na revisão visual.
- [Descrições dos atalhos desatualizadas ao surgirem novos itens] → o campo `descricao` é obrigatório nos itens de `NAVEGACAO` (teste de unidade).

## Migration Plan

Sem migração de dados. Rollback: reverter o PR. A fase 3b adota os componentes nas demais telas.
