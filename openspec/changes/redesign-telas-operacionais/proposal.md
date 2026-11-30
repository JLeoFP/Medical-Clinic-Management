## Why

A fase 3a (`redesign-inicio-base`) criou `CabecalhoPagina`, `Cartao` e `LinkBotao` e os provou no início, em pacientes e no prontuário. As demais telas internas ainda montam o próprio `<h1 class="mb-4 text-2xl font-semibold">`, agrupam blocos sem superfície e usam links com `underline` ou `rounded-campo border px-3 py-1` (menos de 44 px), pendências da revisão visual da fase 1. Esta é a **fase 3b** do redesenho (DT-50): uniformizar a hierarquia e os alvos de toque nas telas operacionais (RNF-04, RNF-05, RNF-09).

## What Changes

- **`CabecalhoPagina`** no lugar do `h1` próprio em agenda, cobranças, caixa, relatórios, consulta de controles, lista de trabalho (`/app/controles`) e nas quatro telas de admin (médicos, tipos de atendimento, usuários, parâmetros). Textos dos títulos inalterados.
- **`Cartao`** nos blocos de conteúdo: filtros e tabelas de agenda, cobranças, caixa (resumo do fechamento), relatórios e consulta de controles; indicadores de controles (hoje `div` com borda própria); formulários de admin e editor de agenda do médico.
- **`LinkBotao`** nos links que funcionam como ação: "Ver controles" (indicadores) e "Exportar CSV/Excel" (relatórios, `href` de download, variante secundária). Em `dialogo-turno`, as opções de horário, os resultados de paciente e "Trocar" (`<button>` próprios) passam a usar `classesBotao`, com alvo de 44 px e preservando textos, roles e `aria-pressed`.
- **Testes:** Vitest com um teste de `h1` único por tela adotante e dos alvos de 44 px nos links; os E2E existentes continuam verdes sem mudar rotas, textos nem roles.

Fora desta change: portal e recuperar senha (fase 4), migração de `input type=date` e dos demais controles para `app-campo` (pendência do TDD §22.9, tratamento próprio), gráficos, imagens e qualquer mudança de API, dados ou rotas.

## Capabilities

### New Capabilities
Nenhuma.

### Modified Capabilities
- `identidade-visual`: os requisitos de cabeçalho, link com aparência de botão e cartão passam a valer para todas as telas da área interna, não só para as pilotos.

## Impact

- Frontend: `features/{agenda,cobrancas,relatorios,controles,admin/*}` (componentes e specs) e `features/agenda/dialogo-turno.ts`.
- Backend, banco, API, rotas e dependências: sem mudança.
- Rastreabilidade: RNF-04, RNF-05, RNF-09; DT-46, DT-50; TDD §12.3 e §22.9 (fase 3b).
