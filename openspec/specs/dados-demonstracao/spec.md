# dados-demonstracao Specification

## Purpose
Permitir recriar o ambiente de demonstração com dados fictícios que cobrem todos os status do sistema, e documentar o roteiro da apresentação.

## Requirements

### Requirement: Seed de demonstração sob demanda
O sistema SHALL oferecer o comando `--seed-demo`, que insere dados fictícios de demonstração e não roda na inicialização normal da API. Origem: DT-43, TDD §22.6.

#### Scenario: Execução explícita
- **WHEN** a API é iniciada com `--seed-demo` sobre um banco migrado
- **THEN** os dados de demonstração são inseridos e o processo termina com código 0

#### Scenario: Inicialização normal
- **WHEN** a API inicia sem `--seed-demo`
- **THEN** nenhum dado de demonstração é inserido

### Requirement: Idempotência e segurança do seed
O seed SHALL ser idempotente, usar apenas dados fictícios (nomes, documentos e e-mails de domínio reservado), criar contas com senha vinda de configuração e recusar rodar sem esquema migrado. Origem: DT-43, DT-20.

#### Scenario: Segunda execução
- **WHEN** `--seed-demo` roda duas vezes seguidas
- **THEN** a segunda não duplica nenhum registro

#### Scenario: Banco sem migrations
- **WHEN** `--seed-demo` roda sem o esquema migrado
- **THEN** o comando falha com mensagem clara e não cria nada

### Requirement: Cobertura de todos os status
Os dados semeados SHALL incluir um Médico, uma Recepção, pacientes com e sem conta no portal, turnos em todos os status, controles futuros em todos os estados, cobranças registradas e estornadas e um caixa fechado. Origem: DT-43, TDD §22.6.

#### Scenario: Estados presentes
- **WHEN** o seed termina
- **THEN** existe ao menos um registro de cada status de turno, de controle futuro e de cobrança

### Requirement: Roteiro da demonstração
O repositório SHALL conter `docs/demonstracao.md` com o roteiro passo a passo da apresentação, os usuários e as telas de cada passo. Origem: TDD §22.6, §22.7.

#### Scenario: Roteiro executável
- **WHEN** o roteiro é seguido sobre um banco com o seed
- **THEN** cada passo encontra os dados e as telas que ele cita
