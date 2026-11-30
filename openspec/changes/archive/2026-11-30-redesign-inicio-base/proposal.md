## Why

Com tokens, componentes (fase 1) e layout com menu lateral (fase 2) prontos, o `/app/inicio` ainda é um `h1` seguido de listas soltas, sem a identidade das referências (`docs/desing/referencias/`: banner de boas-vindas e atalhos em cartões). Além disso, as telas usam links e botões próprios com menos de 44 px (`underline`, "Novo paciente", "Cancelar", "Voltar") e cada uma monta seu cabeçalho de página, pendências apontadas na revisão visual da fase 1. Esta é a **fase 3a** do redesenho (DT-50): o início e a base compartilhada que a fase 3b aplicará às demais telas (RNF-04, RNF-05, RNF-09).

## What Changes

- **Início (`/app/inicio`)** com banner de boas-vindas (saudação com o nome, frase da clínica e fundo `marca-50` com degradê, sem imagem) e **atalhos em cartões por perfil**, derivados da navegação (ícone, rótulo, descrição curta, seta). Os blocos atuais continuam: turnos de hoje do Médico, indicadores do Administrador e lista de trabalho da Recepção, agora em cartões.
- **Componentes compartilhados novos** em `shared/ui`: `CabecalhoPagina` (título `h1`, subtítulo e ação opcional), `Cartao` (superfície com `rounded-cartao`, borda e `shadow-cartao`) e `LinkBotao` (âncora com a aparência e o alvo mínimo de 44 px do `Botao`, variantes iguais).
- **Adoção piloto nas telas de pacientes e prontuário:** busca, ficha, formulário e prontuário usam `CabecalhoPagina` e `LinkBotao` no lugar de links e botões próprios ("Novo paciente", "Cancelar", "Voltar", "Abrir ficha/prontuário").
- **Testes:** Vitest dos componentes novos e do início (atalhos por perfil, blocos por perfil); os E2E que localizam o link de menu passam a escopar ao `navigation "Principal"`, porque o início agora repete os nomes dos atalhos.

Fora desta change: aplicar `CabecalhoPagina`, `Cartao` e `LinkBotao` às demais telas (agenda, cobranças, caixa, relatórios, controles, admin: fase 3b), portal e recuperar senha (fase 4), imagens, notificações e menu do usuário.

## Capabilities

### New Capabilities
- `inicio-painel`: painel inicial da área interna com boas-vindas, atalhos por perfil e blocos de trabalho por perfil.

### Modified Capabilities
- `identidade-visual`: novos requisitos de cabeçalho de página, cartão e link com aparência de botão com alvo de 44 px.

## Impact

- Frontend: `features/inicio/inicio.ts`, `shared/ui/{cabecalho-pagina,cartao,link-botao}.ts`, `features/pacientes/{buscar-pacientes,ficha-paciente,paciente-form}.ts`, `features/prontuario/prontuario.ts`, `features/controles/indicadores-controles.ts` (cartões), specs e E2E (`e2e/*.spec.ts` que usam `getByRole('link', …)`).
- Dependências, backend, banco, API e rotas: sem mudança.
- Rastreabilidade: RNF-04, RNF-05, RNF-09; DT-46, DT-50; TDD §12.3 e §22.9.
