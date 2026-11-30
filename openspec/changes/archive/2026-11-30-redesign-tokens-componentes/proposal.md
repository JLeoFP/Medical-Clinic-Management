## Why

A interface atual (cabeçalho azul, bordas de campo com contraste 1,48:1, sem sombras e quase sem ícones) não segue as referências visuais da clínica (`docs/desing/referencias/`) nem a regra 60/30/10 pedida pelo usuário. A auditoria do `design-reviewer` (2026-11-30) mostrou que todas as cores já passam por tokens `@theme`, então trocar os tokens e os componentes compartilhados reidenta ~80 % da UI sem tocar nas telas. Esta é a **fase 1** do redesenho (DT-50); as fases seguintes (layout com sidebar e login, início e telas operacionais, portal) dependem destes tokens (RNF-04, RNF-05, RNF-09).

## What Changes

- **Tokens** em `frontend/src/styles.css`: paleta 60/30/10 com acento teal clínico (`fundo`, `superficie`, `texto`, `texto-suave`, `borda`, novo `borda-campo`, `menu*`, `marca-50/300/600/700`, `perigo`/`sucesso`/`aviso` com fundo suave), raios `cartao` e `botao` e sombra `cartao`. `--radius-campo` e os nomes existentes continuam.
- **Tipografia** local (sem CDN): Manrope nos títulos e Inter no corpo, com cifras tabulares nos valores e fallback `system-ui`.
- **Bordas de campos** (`input`, `select`, `textarea`) com contraste ≥ 3:1 via `borda-campo`, sem editar cada template.
- **Componentes compartilhados** (`shared/ui`): `Botao` (variantes `primario`, `secundario`, `perigo`, `fantasma`; alvo mínimo 44 px; raio de botão), `Aviso` (tipos `erro`, `sucesso`, `aviso`, `info` com ícone Lucide e fundo suave; `role` e anúncio mantidos), `Campo` (erros com ícone), `Tabela` (cabeçalho suave, hover, rolagem horizontal), `Diálogo` (raio e sombra de cartão).
- **Testes:** Vitest de `ui.spec.ts` para variantes, ícone e `role` do `Aviso`, alvo do `Botao` e rolagem da `Tabela`; teste de contraste que valida os pares de cor de DT-50; suíte Vitest e E2E existentes continuam verdes sem alterar rótulos nem roles.

Fora desta change: layout com sidebar, login, início, agenda, cobranças, caixa, relatórios, portal (fases 2 a 4); fotos e logo; modo escuro.

## Capabilities

### New Capabilities
- `identidade-visual`: paleta 60/30/10, tokens, tipografia e comportamento visual dos componentes compartilhados (contraste, estados com ícone e texto, alvos de toque).

### Modified Capabilities
<!-- Nenhuma: `spa-base` define o shell e as rotas; o comportamento funcional das telas não muda. -->

## Impact

- Frontend: `src/styles.css`, `shared/ui/{botao,aviso,campo,tabela,dialogo}.ts`, `ui.spec.ts` e novo `shared/ui/paleta.ts`; dependências novas `@fontsource-variable/manrope` e `@fontsource-variable/inter` (fonte local, sem nova biblioteca de UI, DT-46).
- Backend, banco e API: sem mudança.
- Rastreabilidade: RNF-04, RNF-05, RNF-09; DT-46, DT-50; TDD §12.3.
