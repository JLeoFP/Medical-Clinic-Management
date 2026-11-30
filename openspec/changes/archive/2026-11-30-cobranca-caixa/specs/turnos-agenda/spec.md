## MODIFIED Requirements

### Requirement: Cancelamento de turno
O sistema SHALL permitir a Administrador e Recepção cancelar um turno `Agendado`, com motivo opcional, sem apagar o registro e sem exigir antecedência mínima (API-32). Turno com cobrança ativa MUST ser recusado com 422 `turno.possui_cobranca` até que a cobrança seja estornada. Origem: RF-18, DT-15, RF-29.

#### Scenario: Cancelamento válido
- **WHEN** a Recepção cancela um turno `Agendado`
- **THEN** o turno passa a `Cancelado` com `cancelado_em` e motivo, e continua consultável

#### Scenario: Turno já cancelado ou atendido
- **WHEN** a Recepção tenta cancelar um turno `Cancelado` ou `Atendido`
- **THEN** a resposta é 422 com `code` `turno.status_invalido`

#### Scenario: Turno com cobrança ativa
- **WHEN** a Recepção tenta cancelar um turno `Agendado` que já tem cobrança ativa
- **THEN** a resposta é 422 com `code` `turno.possui_cobranca` e o turno permanece `Agendado`

#### Scenario: Turno com cobrança estornada
- **WHEN** a única cobrança do turno foi estornada e a Recepção o cancela
- **THEN** o cancelamento é aceito
