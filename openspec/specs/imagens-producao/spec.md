# imagens-producao Specification

## Purpose
Definir as imagens de produção `api`, `migrator` e `web`, construídas a partir do repositório e publicáveis no GHCR, para o compose de produção usar exatamente o que o CI construiu.

## Requirements

### Requirement: Imagem da API sem privilégios
A imagem `api` SHALL conter apenas o runtime ASP.NET e a aplicação publicada em Release, rodar com usuário não-root e ouvir na porta 8080. Origem: DT-34, DT-36.

#### Scenario: Usuário do processo
- **WHEN** o contêiner `api` está em execução
- **THEN** o processo não roda como root e `/health/ready` responde 200 com o banco migrado

### Requirement: Imagem do migrator
A imagem `migrator` SHALL conter o migrations bundle do EF Core e aplicar as migrations com o papel dono do banco a partir de uma connection string recebida na execução, sem conter segredos. Origem: DT-36, TDD §9.3.

#### Scenario: Banco vazio
- **WHEN** o `migrator` roda contra um PostgreSQL vazio
- **THEN** o esquema é criado e o processo termina com código 0

#### Scenario: Segunda execução
- **WHEN** o `migrator` roda de novo sem migrations pendentes
- **THEN** nada muda e o código de saída é 0

### Requirement: Imagem da SPA com Nginx
A imagem `web` SHALL conter o build de produção do Angular e o Nginx configurado por `deploy/nginx.conf.template`, sem Node nem fontes. Origem: DT-41.

#### Scenario: Conteúdo da imagem
- **WHEN** a imagem `web` é inspecionada
- **THEN** ela contém os arquivos estáticos e a configuração gerada, e `nginx -t` é válido

### Requirement: Imagens sem segredos nem lixo de build
Nenhuma imagem SHALL conter `.env`, credenciais ou `node_modules`, e o contexto de build SHALL ignorar o que não faz parte da imagem. Origem: DT-20.

#### Scenario: Contexto limpo
- **WHEN** as imagens são construídas
- **THEN** `.dockerignore` exclui `node_modules`, `dist`, `.env` e diretórios de build
