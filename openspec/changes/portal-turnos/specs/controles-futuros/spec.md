## MODIFIED Requirements

### Requirement: Vínculo entre turno e controle
O sistema SHALL vincular o controle ao turno marcado pela Recepção ou pelo portal: com `controleId` informado na marcação da Recepção (campo opcional de API-30) ou, na ausência dele — sempre no portal —, o controle `NaJanela`/`Contatado` mais antigo do mesmo paciente e médico; o controle passa a `Agendado` e sai da lista de trabalho. Ao cancelar o turno, pela Recepção ou pelo portal, o controle volta a `NaJanela`; ao atender o turno vai a `Realizado`, tudo na mesma transação do turno. Origem: RF-13, HU-03, HU-06.

#### Scenario: Turno marcado para um controle
- **WHEN** a Recepção marca um turno para a Ana com o médico responsável, existindo um controle `Contatado` dela
- **THEN** o controle passa a `Agendado` e deixa a lista de trabalho

#### Scenario: Turno marcado pelo portal
- **WHEN** a Ana marca pelo portal um turno com o médico de um controle `NaJanela` dela
- **THEN** o controle passa a `Agendado` e deixa a lista de trabalho

#### Scenario: Atendimento registrado
- **WHEN** o Médico registra a evolução do turno vinculado
- **THEN** o controle passa a `Realizado`

#### Scenario: Turno cancelado
- **WHEN** o turno vinculado é cancelado
- **THEN** o controle volta a `NaJanela` sem turno e reaparece na lista de trabalho

#### Scenario: Turno cancelado pelo portal
- **WHEN** a Ana cancela pelo portal o turno vinculado, respeitando a antecedência mínima
- **THEN** o controle volta a `NaJanela` e reaparece na lista de trabalho

#### Scenario: `controleId` inválido
- **WHEN** o `controleId` é de outro paciente ou não está `NaJanela`/`Contatado`
- **THEN** a resposta é 422 com `code` `controle.nao_vinculavel` e nenhum turno é criado

#### Scenario: Marcação sem controle elegível
- **WHEN** o paciente não tem controle `NaJanela`/`Contatado` com o médico
- **THEN** o turno é marcado normalmente e nenhum controle é alterado
