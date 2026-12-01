## Why

O início do paciente (`/portal/inicio`) afirma "Você não tem turnos agendados" enquanto os turnos ainda carregam e também quando a consulta falha (o `catch` engole o erro). O paciente pode concluir que perdeu o turno e marcar outro, e o leitor de tela anuncia a informação falsa. O título também vira "Olá, undefined" sem nome e usa o nome completo, que quebra em várias linhas em 360 px.

## What Changes

- **Carregando:** enquanto a API-33 não responde, mostrar "Carregando seus turnos…" (`role="status"`) no lugar do texto de próximo turno.
- **Erro:** se a API-33 falhar, mostrar um aviso de erro "Não foi possível carregar seus turnos. Tente novamente." (componente `Aviso`, anunciado como alerta), sem afirmar que não há turnos; os atalhos "Marcar um turno" e "Meus turnos" continuam visíveis.
- **Saudação:** "Olá, {primeiro nome}", ignorando espaços extras; sem nome disponível, apenas "Olá".
- **Sem mudança:** o texto do próximo turno, os atalhos, o backend, a API e as regras de negócio.

PRD e TDD **não mudam**: é a correção de um comportamento já esperado de RF-22, RF-23 e HU-06/HU-11, sem novo requisito funcional nem decisão técnica.

Fora desta change: botão "Tentar novamente" (o "Meus turnos" e recarregar a página bastam), tela de início com mais informações e o painel institucional do login (PR #43).

## Capabilities

### New Capabilities
- `portal-inicio`: estados (carregando, com turno, sem turnos, erro) e saudação do início do paciente. Hoje só as rotas estão especificadas, em `spa-base`.

### Modified Capabilities
Nenhuma.

## Impact

- Frontend: `features/portal/inicio-portal.ts`; testes `portal-turnos.spec.ts` (bloco `InicioPortal`); E2E `portal-conta.spec.ts` (esperam o título com o nome completo) e `portal-turnos.spec.ts`.
- Backend, banco, API e dependências: sem mudança.
- Rastreabilidade: RF-22, RF-23, HU-06, HU-11; RNF-04, RNF-05, RNF-09; DT-50 (identidade visual).
