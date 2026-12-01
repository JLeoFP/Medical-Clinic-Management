## ADDED Requirements

### Requirement: Cobertura das entidades auditadas
Toda entidade listada no TDD §13.4 (`evolucoes`, `controles_futuros`, `tentativas_contato`, `cobrancas`, `fechamentos_caixa`, `turnos`, `pacientes` e `parametros`) SHALL ser auditada na criação e na alteração, e uma verificação automatizada SHALL falhar se alguma deixar de ser. Origem: RNF-03, DT-19, TDD §13.4.

#### Scenario: Entidade esquecida
- **WHEN** uma das entidades da lista deixa de implementar a marca de auditoria
- **THEN** a suíte falha nomeando a entidade

#### Scenario: Criação de turno
- **WHEN** a Recepção marca um turno
- **THEN** existe uma linha `Criacao` de `turnos` com o usuário e o `correlation_id`

### Requirement: Registro de estorno
O estorno de uma cobrança SHALL gravar uma linha `Estorno` na auditoria, com o usuário e o valor anterior e o novo das colunas alteradas. Origem: RNF-03, DT-19, TDD §13.4.

#### Scenario: Estorno de cobrança
- **WHEN** a Recepção estorna uma cobrança registrada
- **THEN** a auditoria contém uma linha `Estorno` da cobrança com o usuário que estornou

### Requirement: Leitura clínica auditada
A leitura da ficha do paciente e do prontuário SHALL gravar `Leitura` com o usuário e o `paciente_id`, e a Recepção nunca SHALL receber conteúdo clínico. Origem: RNF-01, RNF-03.

#### Scenario: Médico abre o prontuário
- **WHEN** um Médico lista as evoluções de um paciente
- **THEN** existe uma linha `Leitura` de `Evolucao` com seu usuário e o `paciente_id`
