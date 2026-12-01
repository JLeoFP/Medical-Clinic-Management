# usabilidade-basica Specification

## Purpose
Medir de forma automatizada a acessibilidade básica das telas principais e o requisito RNF-04 de poucos passos nas tarefas principais.

## Requirements

### Requirement: Acessibilidade básica verificada
As telas principais (entrar, início, pacientes, agenda, cobranças, caixa e portal) SHALL passar na verificação automatizada de acessibilidade sem violações de impacto sério ou crítico. Origem: RNF-09, TDD §22.6.

#### Scenario: Tela com violação
- **WHEN** uma tela principal tem uma violação de impacto sério ou crítico
- **THEN** o E2E falha indicando a regra e o elemento

### Requirement: Marcar turno em até 3 telas
A Recepção SHALL conseguir marcar um turno percorrendo no máximo 3 telas, contando a partir do início, e o E2E SHALL medir esse percurso. Origem: RNF-04, HU-06.

#### Scenario: Percurso da Recepção
- **WHEN** a Recepção parte do início e marca um turno
- **THEN** passa por no máximo 3 telas até a confirmação

### Requirement: Controles a 1 clique do início
A lista de controles SHALL ser acessível a 1 clique a partir do início, para os perfis que a veem. Origem: RNF-04.

#### Scenario: Atalho no início
- **WHEN** a Recepção abre o início e aciona o atalho "Controles"
- **THEN** a lista de trabalho de controles é aberta
