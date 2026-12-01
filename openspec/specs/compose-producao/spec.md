# compose-producao Specification

## Purpose
Definir o compose de produção usado na EC2 de demonstração: serviços, limites de recursos, saúde, logs e segredos, mais o smoke test que o valida.

## Requirements

### Requirement: Serviços e rede interna
`deploy/docker-compose.prod.yml` SHALL definir `web`, `api`, `migrator` e `postgres:17`, publicar somente a porta do `web` e manter `api` e `postgres` apenas na rede interna. Origem: DT-41, TDD §18.2.

#### Scenario: Portas expostas
- **WHEN** o compose sobe
- **THEN** apenas o `web` tem porta publicada no host

### Requirement: Limites de memória da t3.small
Os contêineres SHALL ter limites de memória de 768 MB (`api`), 512 MB (`postgres`, com `shared_buffers=128MB`) e 64 MB (`web`). Origem: DT-41, TDD §18.2.

#### Scenario: Uso sob carga de fumaça
- **WHEN** o ensaio local roda o smoke e o E2E de login com os limites aplicados
- **THEN** nenhum contêiner é encerrado por falta de memória e o `docker stats` registra o uso

### Requirement: Saúde, reinício e logs
Cada serviço de longa duração SHALL ter `healthcheck`, `api`, `web` e `postgres` SHALL reiniciar com `unless-stopped`, e os logs SHALL usar `json-file` com rotação de 10 MB e 5 arquivos. Origem: DT-42, TDD §16.

#### Scenario: Dependência saudável
- **WHEN** o compose sobe
- **THEN** `api` só inicia com o `postgres` saudável e `web` só com a `api` saudável

### Requirement: Segredos somente por ambiente
O compose SHALL receber connection string, senhas, SMTP, chave do MediatR e a senha inicial do administrador por `.env`, versionando apenas `deploy/.env.example` sem valores reais. Origem: DT-20.

#### Scenario: Variável obrigatória ausente
- **WHEN** `POSTGRES_PASSWORD` ou `CLINICA_APP_SENHA` não está definida
- **THEN** `docker compose config` falha apontando a variável

### Requirement: Migrations e seed antes do uso
A subida SHALL executar o `migrator` antes da API e o seed de demonstração SHALL poder rodar com `docker compose run --rm api --seed-demo`. Origem: DT-36, DT-43.

#### Scenario: Primeira subida
- **WHEN** `docker compose run --rm migrator` e depois `up -d` rodam sobre volume vazio
- **THEN** a API fica saudável e o administrador inicial consegue entrar

### Requirement: Smoke test do ambiente
`deploy/smoke.sh` SHALL verificar, contra uma URL base, `/health/ready` 200, a SPA com a CSP, `GET /api/v1/auth/sessao` 200 ou 204 e a escrita sem token → 400. Origem: DT-42, TDD §18.3.

#### Scenario: Ambiente saudável
- **WHEN** `smoke.sh` roda contra o compose em pé
- **THEN** termina com código 0

#### Scenario: Escrita sem token aceita
- **WHEN** o ambiente aceitaria uma escrita sem `X-XSRF-TOKEN`
- **THEN** o smoke falha com código diferente de 0
