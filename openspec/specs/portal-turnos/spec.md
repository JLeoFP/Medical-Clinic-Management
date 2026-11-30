# portal-turnos Specification

## Purpose
Permitir que o paciente autenticado no portal consulte, marque, reprograme e cancele os próprios turnos sem depender da clínica, respeitando a janela de agenda e a antecedência mínima de cancelamento.

## Requirements

### Requirement: Meus turnos
O sistema SHALL listar ao Paciente autenticado apenas os próprios turnos (API-33), marcados por ele ou pela clínica, com médico, tipo de atendimento, início, fim e situação, no fuso da clínica e ordenados por início. Origem: RF-22, RF-23, HU-11.

#### Scenario: Turnos marcados pela clínica aparecem
- **WHEN** a Recepção marca um turno para a Ana e ela abre "Meus turnos"
- **THEN** o turno aparece na lista com a origem da marcação

#### Scenario: Isolamento entre pacientes
- **WHEN** a Ana consulta seus turnos existindo turnos de outros pacientes
- **THEN** a resposta contém apenas turnos da Ana

#### Scenario: Paciente sem turnos
- **WHEN** o paciente não tem nenhum turno
- **THEN** a lista é vazia e a SPA oferece marcar um turno

#### Scenario: Perfil interno
- **WHEN** um usuário interno chama a API-33
- **THEN** a resposta é 403

### Requirement: Marcação de turno pelo portal
O sistema SHALL permitir ao Paciente marcar um turno informando médico, tipo de atendimento e horário livre (API-34). O paciente do turno é sempre o da sessão, nunca o do corpo da requisição. Valem as regras da marcação pela Recepção (slot da agenda, janela, médico e tipo ativos, unicidade do horário) e a origem do turno é `Portal`. Origem: RF-17, RF-19, RF-22, HU-06.

#### Scenario: Marcação dentro da janela
- **WHEN** a Ana escolhe médico, tipo, uma data dentro da janela e um horário livre
- **THEN** o turno é criado como `Agendado` com origem `Portal` e o horário deixa de aparecer como livre

#### Scenario: Data fora da janela
- **WHEN** o paciente consulta horários de uma data além da janela de agenda
- **THEN** a resposta é 422 com `code` `turno.fora_da_janela` e a SPA não oferece horários

#### Scenario: Horário tomado por outra pessoa
- **WHEN** o horário escolhido é ocupado por outro turno antes da confirmação
- **THEN** a resposta é 409 com `code` `turno.horario_ocupado` e nenhum turno é criado

#### Scenario: Corpo com outro paciente
- **WHEN** o corpo da requisição traz o identificador de outro paciente
- **THEN** o turno é criado para o paciente da sessão

#### Scenario: Conta com cadastro pendente
- **WHEN** a conta ainda não tem cadastro de paciente concluído e tenta marcar
- **THEN** a resposta é 403 e nenhum turno é criado

#### Scenario: Perfil interno
- **WHEN** um usuário interno chama a API-34
- **THEN** a resposta é 403

### Requirement: Cancelamento pelo portal com antecedência mínima
O sistema SHALL permitir ao Paciente cancelar um turno seu `Agendado` (API-36) somente quando o início estiver a pelo menos a antecedência mínima configurada (padrão 24 h) do instante atual; caso contrário MUST recusar com 422 `turno.antecedencia_insuficiente` e orientar a contatar a clínica. Turno com cobrança ativa MUST ser recusado com 422 `turno.possui_cobranca`, orientando a contatar a clínica. Turno de outro paciente responde 404. Origem: RF-23, RN-08, HU-07, RF-29.

#### Scenario: Cancelamento dentro do prazo
- **WHEN** a antecedência mínima é de 24 h e a Ana cancela um turno que começa em 3 dias
- **THEN** o turno passa a `Cancelado` e o horário volta a ficar livre

#### Scenario: Cancelamento fora do prazo
- **WHEN** a antecedência mínima é de 24 h e a Ana tenta cancelar um turno que começa em 10 horas
- **THEN** a resposta é 422 com `code` `turno.antecedencia_insuficiente`, o turno permanece `Agendado` e a mensagem orienta contatar a clínica

#### Scenario: Antecedência configurável
- **WHEN** o Administrador altera a antecedência para 48 h e o turno começa em 30 horas
- **THEN** o cancelamento pelo portal é recusado

#### Scenario: Turno de outro paciente
- **WHEN** a Ana tenta cancelar um turno de outro paciente
- **THEN** a resposta é 404 e o turno não é alterado

#### Scenario: Turno que não está agendado
- **WHEN** a Ana tenta cancelar um turno já cancelado ou atendido
- **THEN** a resposta é 422 com `code` `turno.status_invalido`

#### Scenario: Turno já pago
- **WHEN** a Ana tenta cancelar, dentro do prazo, um turno que já tem cobrança ativa
- **THEN** a resposta é 422 com `code` `turno.possui_cobranca`, o turno permanece `Agendado` e a mensagem orienta contatar a clínica

### Requirement: Reprogramação pelo portal com antecedência mínima
O sistema SHALL permitir ao Paciente reprogramar um turno seu `Agendado` para outro horário livre do mesmo médico (API-35), exigindo a antecedência mínima sobre o horário atual do turno e aplicando ao novo horário as regras de marcação (slot, janela, unicidade). O turno mantém identidade e vínculo com o controle; se qualquer regra falhar, o turno original permanece. Origem: RF-23, RN-08, HU-07.

#### Scenario: Reprogramação válida
- **WHEN** a Ana reprograma, com mais de 24 h de antecedência, um turno para outro horário livre do mesmo médico
- **THEN** o turno muda de horário mantendo o mesmo identificador e o horário antigo fica livre

#### Scenario: Turno atual dentro da antecedência
- **WHEN** o turno atual começa em menos de 24 h
- **THEN** a resposta é 422 com `code` `turno.antecedencia_insuficiente` e o horário não muda

#### Scenario: Novo horário ocupado
- **WHEN** o novo horário já está ocupado
- **THEN** a resposta é 409 com `code` `turno.horario_ocupado` e o turno original permanece

#### Scenario: Turno de outro paciente
- **WHEN** a Ana tenta reprogramar um turno de outro paciente
- **THEN** a resposta é 404

### Requirement: Tipos de atendimento visíveis no portal
O sistema SHALL oferecer ao Paciente a lista de tipos de atendimento ativos (API-49), ordenada por nome, com apenas identificador e nome, sem tarifas. Origem: RF-20, RF-22.

#### Scenario: Lista sem valores
- **WHEN** o paciente abre a marcação de turno
- **THEN** a lista traz só tipos ativos e nenhum valor monetário

#### Scenario: Perfil interno
- **WHEN** um usuário interno chama a API-49
- **THEN** a resposta é 403
