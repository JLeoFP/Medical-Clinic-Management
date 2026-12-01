## Why

A Fase 4b do roadmap (TDD §22.6) deixa o deploy pronto antes de gastar créditos da AWS (Fase 5): imagens de produção, Nginx, compose de produção e pipeline, tudo ensaiado localmente. Verificado no repositório: só existem imagens de desenvolvimento (`backend/Dockerfile` com SDK e `ef database update`; `frontend/Dockerfile` com `ng serve`), nenhum arquivo em `deploy/`, nenhum `deploy.yml` (só `ci.yml`), e a API não honra `X-Forwarded-*` — atrás do Nginx e do CloudFront ela veria o IP do proxy (o rate limiting por IP e a auditoria ficariam errados) e o esquema HTTP (cookies `__Host-` e anti-CSRF exigem HTTPS; hoje só o atalho de desenvolvimento `Seguranca:TratarComoHttps` contorna isso).

## What Changes

- **Imagens:** `api` (já existente, agora sem root), `migrator` (migrations bundle do EF Core, executado antes da API) e `web` (build Angular + Nginx), construídas pelos Dockerfiles do repositório e publicáveis no GHCR.
- **Nginx:** `deploy/nginx.conf.template` com fallback da SPA, cache por tipo de arquivo, proxy de `/api` e `/health`, cabeçalhos de segurança e a CSP **gerada a partir de `frontend/csp.json`** no build da imagem (fonte única, DT-22).
- **API atrás do proxy:** `UseForwardedHeaders` configurável, para IP de origem e esquema HTTPS corretos (rate limiting, auditoria, cookies).
- **Compose de produção:** `deploy/docker-compose.prod.yml` (`web`, `api`, `migrator`, `postgres:17`), limites de memória da t3.small, healthchecks, rotação de logs, segredos só por `.env`; `deploy/.env.example` e `deploy/smoke.sh`.
- **Pipeline:** `deploy.yml` (E2E → imagens no GHCR → deploy por SSM com OIDC → smoke), com a etapa de implantação desligada até a Fase 5 por uma variável do repositório.
- **Documentação:** `deploy/README.md` com o passo a passo manual da infraestrutura (EC2, security group, role OIDC, CloudFront, Budgets) e o resultado do ensaio local.
- **Ensaio local:** o compose de produção sobe com as imagens construídas, migra, semeia e passa no smoke de login, recarga com sessão e escrita sem token (400) por trás do Nginx, com `docker stats` sob os limites.

Fora desta change: criação da infraestrutura na AWS, CloudFront, HSTS (response headers policy do CloudFront), Elastic IP, swap e Budgets (Fase 5); mudança de regra de negócio, de API pública ou de banco.

## Capabilities

### New Capabilities
- `imagens-producao`: imagens `api`, `migrator` e `web` reprodutíveis e publicáveis (DT-34, DT-36).
- `proxy-web`: comportamento do Nginx — SPA, cache, proxy e cabeçalhos (DT-22, DT-41).
- `compose-producao`: compose de produção, limites, healthchecks, segredos e smoke (DT-20, DT-41, DT-42).
- `pipeline-deploy`: `deploy.yml` com E2E, publicação no GHCR e implantação por SSM/OIDC (DT-36).

### Modified Capabilities
- `plataforma-api`: origem real do cliente atrás do proxy.
- `cabecalhos-seguranca`: a CSP do Nginx vem de `csp.json`.

## Impact

- Backend: `Clinica.Api` (`UseForwardedHeaders` por configuração), `backend/Dockerfile` (alvos `api` sem root e `migrator`), testes de integração novos.
- Frontend/infra: `deploy/` (template do Nginx, gerador, compose, `.env.example`, `smoke.sh`, `Dockerfile.web`, README), `.dockerignore`, `.github/workflows/deploy.yml`, passo de teste do gerador no `ci.yml`.
- Docs: TDD §13.5, §18.3 e §22.6.
- Banco: sem migration.
- Rastreabilidade: RNF-02, RNF-05; DT-20, DT-22, DT-34, DT-36, DT-41, DT-42, DT-43, DT-45; TDD §9.3, §13.5, §18, §22.6.
