## ADDED Requirements

### Requirement: Telas de turnos no portal
A SPA SHALL oferecer ao Paciente, em `/portal/turnos`, a lista dos próprios turnos e, em `/portal/turnos/novo`, a marcação em passos (médico, tipo, data, horário livre, confirmação), utilizáveis a partir de 360 px e acessíveis por teclado e leitor de tela. Origem: RF-22, RNF-05, RNF-09, HU-06.

#### Scenario: Marcar um turno em 360 px
- **WHEN** o paciente, em viewport de 360 px, escolhe médico, tipo, data e horário e confirma
- **THEN** o turno aparece em "Meus turnos" sem rolagem horizontal

#### Scenario: Sem horários na data
- **WHEN** a data escolhida não tem horários livres ou está fora da janela
- **THEN** a SPA informa que não há horários e sugere outra data

#### Scenario: Horário ocupado
- **WHEN** a API responde 409 `turno.horario_ocupado` na confirmação
- **THEN** a SPA mantém o paciente na escolha de horário, recarrega os horários livres e informa que o horário foi reservado por outra pessoa

### Requirement: Cancelar e reprogramar turnos no portal
A SPA SHALL oferecer cancelar (com confirmação) e reprogramar nos turnos do Paciente somente quando a antecedência mínima permitir, e MUST exibir a orientação de contatar a clínica quando não permitir ou quando a API responder `turno.antecedencia_insuficiente`. Origem: RF-23, RN-08, HU-07.

#### Scenario: Cancelamento fora do prazo
- **WHEN** o turno está dentro da antecedência mínima
- **THEN** a SPA não oferece cancelar nem reprogramar e orienta a contatar a clínica; se a API responder 422 `turno.antecedencia_insuficiente`, mostra a mesma orientação

#### Scenario: Confirmação antes de cancelar
- **WHEN** o paciente aciona "Cancelar" em um turno
- **THEN** a SPA pede confirmação e só então chama a API
