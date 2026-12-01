# auditoria Specification

## Purpose
Definir a trilha de auditoria somente inserção para login, falha de login, alterações e leituras marcadas.

## Requirements

### Requirement: Registro de login e falha de login
O sistema SHALL gravar na tabela `auditoria` cada login bem-sucedido (`Login`) e cada falha (`LoginFalho`), com instante, usuário (quando conhecido), perfil, IP e `correlation_id`. Origem: RNF-03, DT-19.

#### Scenario: Login do administrador
- **WHEN** o administrador faz login com sucesso
- **THEN** existe uma linha de auditoria `Login` com seu `usuario_id`

#### Scenario: Senha incorreta
- **WHEN** um login falha
- **THEN** existe uma linha `LoginFalho` sem a senha informada

### Requirement: Auditoria automática de alterações
O sistema SHALL gravar `Criacao`/`Alteracao`/`Estorno` com `dados_antes` e `dados_depois` (apenas colunas alteradas) para as entidades auditadas, sem exigir código nos casos de uso. Origem: DT-19.

#### Scenario: Alteração de parâmetro
- **WHEN** uma entidade auditada é alterada e salva
- **THEN** a auditoria contém o valor anterior e o novo apenas das colunas alteradas

### Requirement: Auditoria de leitura declarativa
Queries marcadas como auditáveis SHALL gerar um registro `Leitura` com o usuário e, quando aplicável, o `paciente_id`.

#### Scenario: Query marcada
- **WHEN** uma query marcada como auditável é executada
- **THEN** uma linha `Leitura` é gravada

### Requirement: Trilha somente inserção
A tabela `auditoria` SHALL ser somente inserção: o usuário de banco da aplicação MUST NOT ter `UPDATE` nem `DELETE` sobre ela. Origem: RNF-03.

#### Scenario: Tentativa de alteração
- **WHEN** a aplicação tenta `UPDATE` ou `DELETE` em `auditoria`
- **THEN** o banco rejeita a operação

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
