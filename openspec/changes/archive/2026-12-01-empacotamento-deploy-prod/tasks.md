## 1. API atrás do proxy

- [x] 1.1 `Seguranca:EncaminhamentoProxy:Habilitado` em `Program.cs`: `UseForwardedHeaders` com `XForwardedFor | XForwardedProto`, `ForwardLimit = 2` e redes/proxies conhecidos limpos, antes de `UseRateLimiter` (D5); testes de integração: IP do auditoria é o do cliente e esquema HTTPS com a opção ligada, e `X-Forwarded-For` ignorado com a opção desligada; verificar com `dotnet test` do projeto de integração

## 2. Imagens de produção

- [x] 2.1 `backend/Dockerfile`: `api` com usuário não-root e novo alvo `migrator` com o migrations bundle (D1); verificar com `docker build --target api|migrator`, `docker run --rm --entrypoint id` (não root) e o `migrator` contra um PostgreSQL vazio e de novo (código 0 nas duas)
- [x] 2.2 `deploy/nginx.conf.template` + `deploy/gerar-nginx-conf.mjs` + `deploy/gerar-nginx-conf.test.mjs` (D2, D4) e passo `node --test deploy/gerar-nginx-conf.test.mjs` no job `frontend` do `ci.yml`; testes: serialização igual à do `angular.json`, marcador substituído, cabeçalhos em cada `location`; verificar com `node --test deploy/gerar-nginx-conf.test.mjs`
- [x] 2.3 `deploy/Dockerfile.web` e `.dockerignore` (D3); verificar com `docker build`, `docker run --rm <web> nginx -t` e ausência de Node, `.env` e `node_modules` na imagem

## 3. Compose de produção

- [x] 3.1 `deploy/docker-compose.prod.yml` e `deploy/.env.example` (D6): serviços, limites de memória, healthchecks, rotação de logs, rede interna e variáveis obrigatórias; verificar com `docker compose config` (falha sem `POSTGRES_PASSWORD`/`CLINICA_APP_SENHA`) e conferência de que só o `web` publica porta
- [x] 3.2 `deploy/smoke.sh` (D7); verificar rodando contra o compose em pé (código 0) e contra uma API que aceita escrita sem token, simulada, ou lendo o script (código ≠ 0)

## 4. Ensaio local

- [x] 4.1 Ensaio do compose de produção (D9): migrar, subir, semear, `smoke.sh`, `login.spec.ts` e `csp.spec.ts` com `E2E_BASE_URL`, `docker stats` e `OOMKilled=false`; registrar as evidências no `deploy/README.md`

## 5. Pipeline

- [x] 5.1 `.github/workflows/deploy.yml` (D8): `e2e`, `imagens` e `implantar` desligado por `DEPLOY_HABILITADO`, OIDC e SSM; verificar com `actionlint` (ou validação de YAML equivalente) e executando localmente o que o job `e2e` faz (compose de desenvolvimento + Playwright)

## 6. Documentação e fechamento

- [x] 6.1 `deploy/README.md` com o passo a passo manual da infraestrutura (EC2 com swap e Elastic IP, security group, instance profile do SSM, role OIDC, CloudFront com os comportamentos `/api/*` e `/*`, Budgets, variáveis e segredos do repositório) e o resultado do ensaio; verificar relendo cada passo contra TDD §18.2 e §18.3
- [x] 6.2 Atualizar o TDD: §13.5 (encaminhamento), §18.3 (health em `/health/ready`, `nginx.conf` gerado, variável `DEPLOY_HABILITADO`) e §22.6 (estado da 4b)
- [x] 6.3 Rodar `dotnet build`, `dotnet format --verify-no-changes`, `dotnet test`, `npm run format:check`, `ng lint`, `ng build` e a suíte Vitest; todos verdes
- [ ] 6.4 Abrir o PR com `.github/pull_request_template.md`

## Workflow follow-up

- Após o merge: `openspec-sync-specs` e `openspec-archive-change` em PR separado, como nas fases anteriores.
