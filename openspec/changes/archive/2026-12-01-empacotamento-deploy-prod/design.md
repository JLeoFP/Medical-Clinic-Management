# Design

## Context

Fase 4b do roadmap (TDD §22.6). Observado no repositório:

- `backend/Dockerfile` tem alvos de desenvolvimento: `fonte` (SDK), `migrador` (`dotnet ef database update`), `publicacao` e `api` (runtime ASP.NET, root, porta 8080). `frontend/Dockerfile` roda `ng serve`. Não há `deploy/`, `.dockerignore` nem `deploy.yml`; o `ci.yml` só tem os jobs `backend` e `frontend`.
- A API não usa `UseForwardedHeaders`. O atalho `Seguranca:TratarComoHttps` (só em Development) força o esquema HTTPS; o rate limiting por IP e `UsuarioAtualHttp.Ip` usam `Connection.RemoteIpAddress`.
- Health checks vivem em `/health` e `/health/ready` (fora de `/api/v1`); o TDD §18.3 cita `/api/v1/health/ready`, o que não existe.
- Configuração por ambiente: `ConnectionStrings__Clinica`, `ADMIN_EMAIL`, `ADMIN_SENHA_INICIAL`, `MediatR__LicenseKey`, `Smtp__*`, `Portal__UrlBase`, `DEMO_SENHA`; o papel restrito `clinica_api` nasce do script `docker/postgres/01-papel-aplicacao.sh` (usa `CLINICA_APP_SENHA`).
- `frontend/csp.json` é a política única; o E2E `csp.spec.ts` já compara `csp.json`, `angular.json` e o cabeçalho servido.

## Goals / Non-Goals

**Goals:** imagens de produção reprodutíveis; Nginx com a CSP derivada de `csp.json`; compose de produção dentro dos limites da t3.small; pipeline pronto, mas inerte até a Fase 5; ensaio local completo com evidências.

**Non-Goals:** criar infraestrutura AWS, CloudFront, HSTS, Elastic IP, swap e Budgets (Fase 5); IaC; imagens multi-arquitetura (a t3.small é x86_64); mudança de regra de negócio.

## Decisions

### D1. Alvos de produção no `backend/Dockerfile`
Reaproveita o estágio `fonte` e a `api` atual, que passa a rodar com o usuário `app` da imagem aspnet (porta 8080 não exige root). Novo alvo `migrator`: no estágio de build, `dotnet ef migrations bundle --self-contained -r linux-x64 --project src/Clinica.Infrastructure --startup-project src/Clinica.Api -o /efbundle`; a imagem final parte de `mcr.microsoft.com/dotnet/runtime-deps:10.0`, copia só o `efbundle` e tem `ENTRYPOINT ["./efbundle"]`. A connection string vem na execução (`command: ["--connection", "..."]` no compose, interpolada do `.env`), nunca na imagem. O alvo de desenvolvimento `migrador` permanece. *Alternativa:* um Dockerfile separado em `deploy/` — descartada: duplicaria o estágio `fonte`.

### D2. Nginx com a CSP gerada de `csp.json`
`deploy/nginx.conf.template` tem o marcador `__CSP__`. `deploy/gerar-nginx-conf.mjs` (Node, sem dependências) lê `frontend/csp.json`, monta `diretiva valor; ...` (mesma serialização do `angular.json`) e grava a configuração final; o estágio Node de `deploy/Dockerfile.web` o executa depois do `ng build`. Só o template é versionado; `deploy/nginx.conf` é saída gerada (desvio do TDD, que lista o arquivo). `deploy/gerar-nginx-conf.test.mjs` (`node --test`) confere a serialização e roda no `ci.yml`. *Alternativa:* `envsubst` com a CSP em variável — descartada: a fonte única continuaria sendo copiada à mão.

### D3. `Dockerfile.web` com contexto na raiz
Estágio `node:24-alpine`: `npm ci`, `ng build`, gerador; estágio final `nginx:stable-alpine` (sem Node) com os estáticos e a configuração em `conf.d`. O contexto é a raiz do repositório (precisa de `frontend/` e `deploy/`), com `.dockerignore` excluindo `node_modules`, `dist`, `.git`, `.env*`, `bin`, `obj`, `cobertura` e `test-results`.

### D4. Comportamento do Nginx
`listen 80`; `gzip` para texto e JS; `location /api/` e `location = /health` / `/health/` com `proxy_pass http://api:8080`, mantendo `Cookie` e `X-XSRF-TOKEN` (padrão do `proxy_pass`) e `proxy_read_timeout` de 60 s; `location /` com `try_files $uri /index.html`; `location ~* \.(js|css|woff2|ico|png|svg)$` com `Cache-Control: public, max-age=31536000, immutable` (os arquivos do build têm hash); `index.html` com `no-cache`. Os quatro cabeçalhos de segurança usam `always` e são repetidos em cada `location` que define outros `add_header` (o Nginx não herda `add_header` de nível superior quando o bloco define o seu), por isso entram por um `include` de snippet gerado. Os cabeçalhos da API (4a) passam do proxy sem duplicar: nas rotas de proxy o Nginx não acrescenta os de segurança, só `Cache-Control` vem da API. O `/health` fica no mesmo comportamento padrão do CloudFront (`/*`), com `no-store` vindo da API.

### D5. A API atrás do proxy (`UseForwardedHeaders`)
Nova seção `Seguranca:EncaminhamentoProxy` (`Habilitado`, padrão `false`). Quando ligada, `ForwardedHeadersOptions` usa `XForwardedFor | XForwardedProto`, `ForwardLimit = 2` e limpa `KnownIPNetworks`/`KnownProxies`; o middleware vai antes de `UseRateLimiter` e da correlação. A confiança total é aceitável porque, em produção, a API só é alcançável pelo Nginx (rede interna do compose, sem porta publicada) e o Nginx só aceita o CloudFront (security group, Fase 5); `ForwardLimit = 2` lê só os dois últimos saltos (`<cliente>, <borda do CloudFront>`), então um `X-Forwarded-For` forjado pelo cliente não vence. O Nginx envia `X-Forwarded-For: $proxy_add_x_forwarded_for` e `X-Forwarded-Proto` por `map` de `$http_cloudfront_forwarded_proto` com padrão `https` (o CloudFront só entrega HTTPS à origem pelo viewer protocol policy; assim o ensaio local, sem CloudFront, também enxerga HTTPS e os cookies `__Host-` funcionam em `localhost`). *Alternativa:* `real_ip` no Nginx com os ranges do CloudFront — descartada: a lista muda e exigiria manutenção.

### D6. Compose de produção
`deploy/docker-compose.prod.yml`, imagens `${REGISTRO:-ghcr.io/jleofp}/clinica-{web,api,migrator}:${TAG:-local}`. `postgres:17` com `shared_buffers=128MB`, volume nomeado, o script `docker/postgres/01-papel-aplicacao.sh` montado e `mem_limit: 512m`; `migrator` (`restart: "no"`, dono do banco, depende do `postgres` saudável, `mem_limit` livre, usado por `run --rm`); `api` (`mem_limit: 768m`, `restart: unless-stopped`, healthcheck em `/health/ready`, `Seguranca__EncaminhamentoProxy__Habilitado=true`, SMTP e demais variáveis do `.env`); `web` (`mem_limit: 64m`, único com `ports`, `WEB_PORTA` com padrão 80). `x-logging` com `json-file`, `max-size: 10m`, `max-file: 5`. Variáveis obrigatórias com `${VAR:?mensagem}`. `deploy/.env.example` lista as chaves sem valores reais. Sem `mailpit`, `seq` nem Development. O banco usa `pg_isready` no healthcheck.

### D7. `smoke.sh`
Script POSIX com `curl` contra `BASE_URL`: `/health/ready` 200; `GET /` 200 com `Content-Security-Policy` e `Cache-Control: no-cache`; `GET /api/v1/auth/sessao` 200 ou 204 (204 sem sessão; emite o cookie `__Host-XSRF-TOKEN`); `POST /api/v1/auth/logout` sem token → 400 com `seguranca.antiforgery_invalido`. Falha com código ≠ 0 no primeiro desvio. O login e a recarga com sessão ficam no E2E existente (`login.spec.ts`), rodado contra o compose de produção com `E2E_BASE_URL`.

### D8. `deploy.yml`
Disparo: `workflow_run` do `CI` concluído com sucesso na `main`, mais `workflow_dispatch`. Jobs: `e2e` (compose de desenvolvimento com `.env` gerado no runner, `npx playwright install chromium`, `npx playwright test`, derruba o compose); `imagens` (depende de `e2e`; `docker/login-action` no GHCR com o `GITHUB_TOKEN`, `docker/build-push-action` para `api`, `migrator` e `web`, tags `sha-<commit>` e `latest`; repositório e dono em minúsculas); `implantar` (depende de `imagens`; `if: vars.DEPLOY_HABILITADO == 'true'`; `aws-actions/configure-aws-credentials` por OIDC com `vars.AWS_ROLE_ARN` e região `us-east-1`; `aws ssm send-command` ao `vars.EC2_INSTANCE_ID` com script que grava o compose, o `smoke.sh`, o script de init do Postgres e o `.env` (a partir de `secrets.*` e `vars.*`, tudo em base64 no comando; o `GITHUB_TOKEN` da execução autoriza o `docker login` no GHCR), `docker compose pull`, `run --rm migrator`, `up -d` e `smoke.sh`; espera o resultado do comando). Permissões mínimas por job (`packages: write`, `id-token: write` só onde necessário). O pipeline não pode ser executado de ponta a ponta sem AWS: a verificação local é `actionlint` mais a execução real do `e2e` e do build das imagens pelo `docker compose`.

### D9. Ensaio local
`docker compose -f deploy/docker-compose.prod.yml --env-file <.env do ensaio> up` com as imagens construídas localmente (`TAG=local`), porta `WEB_PORTA=8081` (a 4200 e a 5071 são do compose de desenvolvimento, que continua de pé): migra, sobe, semeia (`--seed-demo`), roda `smoke.sh` e `login.spec.ts` + `csp.spec.ts` com `E2E_BASE_URL=http://localhost:8081`, registra `docker stats --no-stream` e confirma ausência de OOM (`docker inspect` `OOMKilled=false`). O resultado entra no `deploy/README.md`. Puxar do GHCR só é possível depois da primeira publicação real (Fase 5); o ensaio usa as mesmas imagens construídas pelos mesmos Dockerfiles.

## Risks / Trade-offs

- [Confiar em todos os proxies na API] → a API não é publicada; o limite de dois saltos neutraliza `X-Forwarded-For` forjado; documentado no README.
- [Cabeçalhos duplicados entre Nginx e API] → o Nginx não acrescenta os de segurança nas rotas de proxy; teste do E2E/smoke confere um de cada.
- [`add_header` não herdado no Nginx] → snippet incluído em cada `location`; o smoke e o teste confirmam os quatro cabeçalhos em `/` e em um `.js`.
- [Bundle do EF sem o runtime correto] → imagem `runtime-deps` com `--self-contained`; verificado rodando o `migrator` em banco vazio e de novo.
- [64 MB para o Nginx] → conteúdo estático e proxy; verificado no `docker stats` e em `OOMKilled`.
- [`deploy.yml` não testável ponta a ponta] → job de implantação inerte por variável, `actionlint`, e E2E/imagens exercitados localmente; primeira execução real vigiada no merge.
- [Ambiente] → Vitest só com `npx ng test --watch=false`; Postgres do compose de desenvolvimento em 5433; reconstruir `web` e esperar `/entrar` 200 antes do Playwright; scripts longos em arquivo.

## Migration Plan

Sem migration nem mudança de dados. Rollback: reverter o PR; a implantação real só existe na Fase 5.

## Open Questions

- Nenhuma que bloqueie a 4b. Pendente da Fase 5: confirmar o nome final das variáveis/segredos do repositório (`DEPLOY_HABILITADO`, `AWS_ROLE_ARN`, `EC2_INSTANCE_ID`) ao criar a infraestrutura.
