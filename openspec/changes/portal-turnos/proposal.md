## Why

O incremento 2a (`portal-conta-acesso`) deixou o paciente com conta, confirmação de e-mail e login, mas `/portal/inicio` ainda é provisório: o paciente não consegue ver nem marcar turnos sozinho. Este é o incremento **2b** da Fase 2 (TDD §22.4, PRD v1.1, tag `v1.1.0`): entrega o objetivo central do portal, marcar, cancelar e reprogramar turnos sem ligar para a clínica (RF-22, RF-23, HU-06, HU-07), respeitando a antecedência mínima configurável (RN-08).

## What Changes

- **Meus turnos (API-33):** `GET /portal/turnos` lista os turnos do paciente logado (marcados por ele ou pela clínica); fecha o passo "ela vê no portal os turnos marcados pela clínica" da HU-11.
- **Marcação (API-34):** `POST /portal/turnos` marca um turno escolhendo médico, tipo de atendimento, data e horário livre (API-28, que já aceita o perfil Paciente). O paciente vem da sessão, nunca do corpo. Mesmas regras da Recepção (janela, grade, `turno.horario_ocupado` com 409) e origem `Portal`. O vínculo automático com o controle futuro vale também aqui (RF-13, HU-06).
- **Reprogramação (API-35) e cancelamento (API-36):** `PUT /portal/turnos/{id}/reprogramar` e `POST /portal/turnos/{id}/cancelar` só aceitam turnos do próprio paciente (de outro → 404, sem revelar existência) e só quando `inicio - agora ≥ antecedência mínima` (parâmetro já existente, padrão 24 h); caso contrário 422 `turno.antecedencia_insuficiente` com a orientação de contatar a clínica (RF-23, RN-08). A antecedência é medida sobre o horário **atual** do turno; na reprogramação o novo horário segue as regras de marcação.
- **Tipos de atendimento para o portal:** `GET /portal/tipos-atendimento` (nova interface, API-49) devolve apenas id e nome dos tipos ativos, sem tarifa; o paciente escolhe o tipo (decisão do usuário em 2026-11-29). A lista de médicos reutiliza API-23.
- **SPA:** `/portal/turnos` (lista, cancelar, reprogramar) e `/portal/turnos/novo` (médico → tipo → data → horário → confirmação), responsivas desde 360 px (RNF-05) e acessíveis; a tela inicial do portal passa a levar aos turnos; mensagens claras para horário ocupado e antecedência insuficiente.
- **Testes:** cenários Gherkin de HU-06 e HU-07 em integração e **E2E fluxo 2** completo em 360 px (conta → confirmação → completar cadastro → marcar → cancelar).

Fora desta change: avisos automáticos por e-mail/WhatsApp (RF-38, v2), edição de dados cadastrais pelo paciente (RN-17), pagamento online, lista de espera. Janela de agenda e antecedência continuam configuráveis só pelo Administrador (CMP-08, já existente).

## Capabilities

### New Capabilities
- `portal-turnos`: consulta dos próprios turnos, marcação, reprogramação e cancelamento pelo paciente autenticado, com isolamento por paciente, antecedência mínima (RN-08) e lista mínima de tipos de atendimento do portal.

### Modified Capabilities
- `controles-futuros`: o vínculo automático entre turno e controle passa a valer também para turnos marcados e cancelados pelo portal (hoje descrito só para a Recepção).
- `spa-base`: a área `/portal` ganha as telas de turnos e a tela inicial deixa de ser provisória.

## Impact

- Backend: novo `PortalTurnosEndpoints` (API-33 a API-36 e API-49), comandos/queries em `Clinica.Application/Agenda` que reutilizam as regras de marcação/reprogramação/cancelamento com o paciente resolvido da sessão (`pacientes.usuario_id`) e a verificação de antecedência; `ITurnos` ganha a listagem por paciente; política `Paciente` já existente. Sem migration: `turnos.origem` já tem `Portal` e o parâmetro de antecedência já existe.
- Frontend: `features/portal` (lista, novo turno, reprogramação), `PortalApi`, reuso de `TurnosApi` e `datas.ts` da agenda; E2E `portal-turnos.spec.ts`.
- Dependências novas: nenhuma.
- Rastreabilidade: RF-13, RF-17, RF-19, RF-22, RF-23, RN-01, RN-08, RNF-05, HU-06, HU-07, HU-11; CMP-04; API-23, API-28, API-33 a API-36, API-49 (nova); TDD §8.4, §22.4.
- Documentos: o TDD recebe API-49 e os contratos de API-33 a API-36; a matriz §21 troca "previsto" por testes reais.
