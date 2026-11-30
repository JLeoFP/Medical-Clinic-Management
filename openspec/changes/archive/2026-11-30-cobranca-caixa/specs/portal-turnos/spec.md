## MODIFIED Requirements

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
