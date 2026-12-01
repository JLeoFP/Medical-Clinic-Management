# pipeline-deploy Specification

## Purpose
Definir o pipeline `deploy.yml`: E2E, publicação das imagens no GHCR e implantação por SSM com OIDC, desligada até existir a infraestrutura da Fase 5.

## Requirements

### Requirement: Disparo após o CI verde
O `deploy.yml` SHALL rodar após o CI bem-sucedido na `main` ou por `workflow_dispatch`, nunca com o CI vermelho. Origem: DT-36, TDD §18.3.

#### Scenario: CI falho na main
- **WHEN** o CI da `main` termina com falha
- **THEN** o `deploy.yml` não executa nenhum job

### Requirement: E2E antes de publicar
O pipeline SHALL subir o compose de desenvolvimento e passar a suíte Playwright antes de publicar qualquer imagem. Origem: DT-36, TDD §17.

#### Scenario: E2E falho
- **WHEN** um teste Playwright falha
- **THEN** nenhuma imagem é publicada

### Requirement: Publicação no GHCR com a tag do commit
O pipeline SHALL construir `web`, `api` e `migrator` e publicá-las no GHCR com a tag do commit, usando apenas o `GITHUB_TOKEN`. Origem: DT-36.

#### Scenario: Imagens publicadas
- **WHEN** o E2E passa
- **THEN** as três imagens existem no GHCR com a tag do SHA do commit

### Requirement: Implantação por SSM com OIDC e desligada por padrão
O job de implantação SHALL assumir uma role IAM por OIDC, executar na instância, via `ssm:SendCommand`, a gravação do `.env`, `docker compose pull`, `run --rm migrator`, `up -d` e o smoke, e SHALL rodar somente quando a variável de repositório `DEPLOY_HABILITADO` for `true`. Origem: DT-36, DT-20, TDD §13.5.

#### Scenario: Antes da Fase 5
- **WHEN** a variável `DEPLOY_HABILITADO` não está definida
- **THEN** o job de implantação é pulado e os de E2E e publicação continuam

#### Scenario: Sem chaves de longa duração
- **WHEN** o workflow é inspecionado
- **THEN** não há chave de acesso AWS nem porta 22; a credencial vem do OIDC
