# Deploy da demonstração

Empacotamento e implantação do ambiente de demonstração (DT-34, DT-36, DT-41; TDD §18). A infraestrutura AWS é criada
**manualmente pelo console** (Fase 5); este diretório entrega tudo o que roda nela.

| Arquivo | Para quê |
|---|---|
| `Dockerfile.web` | Imagem `web`: build Angular + Nginx (contexto de build = raiz do repositório) |
| `nginx.conf.template` | Modelo do Nginx; `gerar-nginx-conf.mjs` injeta a CSP de `frontend/csp.json` no build da imagem |
| `docker-compose.prod.yml` | `web`, `api`, `migrator` e `postgres:17` com limites de memória da t3.small |
| `.env.example` | Variáveis do ambiente (o `.env` real nunca é versionado) |
| `smoke.sh` | Smoke test: saúde, SPA com CSP, sessão e escrita sem token → 400 |

As imagens `api` e `migrator` vêm de `backend/Dockerfile` (alvos `api` e `migrator`); o `.github/workflows/deploy.yml` as publica
no GHCR junto com a `web`, com a tag `sha-<commit>`.

## Ensaio local (obrigatório antes da Fase 5)

```bash
# Imagens (as mesmas que o deploy.yml constrói)
docker build --target api      -t ghcr.io/jleofp/clinica-api:local      backend
docker build --target migrator -t ghcr.io/jleofp/clinica-migrator:local backend
docker build -f deploy/Dockerfile.web -t ghcr.io/jleofp/clinica-web:local .

cp deploy/.env.example deploy/.env   # preencha; use WEB_PORTA=8081 se a 80 estiver ocupada
C="docker compose -f deploy/docker-compose.prod.yml --env-file deploy/.env"
$C run --rm migrator
$C up -d
$C run --rm --no-deps api --seed-demo
sh deploy/smoke.sh http://localhost:8081
cd frontend && E2E_BASE_URL=http://localhost:8081 npx playwright test e2e/login.spec.ts e2e/csp.spec.ts
docker stats --no-stream
```

### Evidências do ensaio (2026-12-01, Docker Desktop, volume vazio)

- `migrator` sobre banco vazio aplicou as 7 migrations (código 0); a segunda execução respondeu "No migrations were applied".
- `api` e `migrator` rodam como `uid=1654(app)`, não como root.
- Os três serviços ficaram `healthy`; só o `web` publica porta (`8081->80`); `api` e `postgres` ficam na rede interna.
- Seed de demonstração concluído por `run --rm --no-deps api --seed-demo`.
- `smoke.sh`: `/health/ready` 200, SPA com CSP e `no-cache`, `/api/v1/auth/sessao` 204 (sem sessão), escrita sem token → 400
  `seguranca.antiforgery_invalido`. Contra um servidor que aceita a escrita, o script sai com código 1.
- Playwright pelo Nginx (build de produção): `login.spec.ts` (login, recarga com sessão, escrita sem token → 400) e `csp.spec.ts`
  (zero violações de CSP e política servida igual a `csp.json`): 5 de 5.
- Arquivo `.js` com hash: `Cache-Control: public, max-age=31536000, immutable` e os quatro cabeçalhos de segurança; rota
  `/app/pacientes` por recarga direta: 200 (fallback da SPA).
- Memória (`docker stats`, ao final): `web` 5 MiB / 64 MiB, `api` 132 MiB / 768 MiB, `postgres` 46 MiB / 512 MiB;
  `OOMKilled=false` e 0 reinícios nos três.

Ainda não ensaiado: o pull das imagens a partir do GHCR (só existe depois da primeira publicação real) e o `deploy.yml` de ponta a
ponta (precisa da AWS). O ensaio usa as mesmas imagens, construídas pelos mesmos Dockerfiles.

## Como a API enxerga o cliente

O Nginx envia `X-Forwarded-For` (acrescentando o IP que o conectou, o da borda do CloudFront) e `X-Forwarded-Proto` (`https`, ou o
valor de `CloudFront-Forwarded-Proto`). A API, com `Seguranca__EncaminhamentoProxy__Habilitado=true` (já no compose), lê só os dois
últimos saltos e confia em qualquer proxy: isso é seguro **somente** porque a API não publica porta e o security group aceita a
porta 80 apenas do CloudFront. Se algo mudar nisso, revise `ForwardedHeadersOptions` em `Program.cs`.

## Passo a passo da infraestrutura (Fase 5)

Região `us-east-1`. Conferir saldo e preços no Billing antes (TDD §22.7).

1. **Budgets:** dois orçamentos do AWS Budgets com alerta por e-mail (DT-42).
2. **Role OIDC do GitHub:** provedor de identidade `token.actions.githubusercontent.com` (público-alvo `sts.amazonaws.com`) e uma
   role cuja política de confiança restringe `sub` a `repo:JLeoFP/Medical-Clinic-Management:ref:refs/heads/main`. Permissões
   mínimas: `ssm:SendCommand` no documento `AWS-RunShellScript` e na instância, e `ssm:GetCommandInvocation`. Guarde o ARN em
   `vars.AWS_ROLE_ARN`.
3. **Security group:** sem porta 22; porta 80 de entrada somente do prefix list gerenciado
   `com.amazonaws.global.cloudfront.origin-facing`.
4. **Instance profile:** role com `AmazonSSMManagedInstanceCore`.
5. **EC2:** `t3.small`, Amazon Linux 2023, EBS gp3 de 20 GB cifrado, **Elastic IP** associado. Instalar Docker e o plugin Compose
   (`dnf install -y docker`, habilitar o serviço e instalar `docker-compose-plugin`), criar **swap de 2 GB** e `mkdir -p /opt/clinica`.
   Guarde o id em `vars.EC2_INSTANCE_ID`.
6. **CloudFront:** origem = DNS público da EC2 (HTTP, porta 80); comportamento `/api/*` com `CachingDisabled`, política de origem
   `AllViewerExceptHostHeader` e todos os métodos HTTP; comportamento padrão `/*` com `CachingOptimized`; redirecionamento HTTP→HTTPS;
   response headers policy com HSTS. Com o domínio `*.cloudfront.net` pronto, defina `vars.PORTAL_URL_BASE=https://<distribuição>`.
   O `/health` cai no comportamento padrão (a API responde `no-store`).
7. **Segredos e variáveis do repositório:**
   - Variáveis: `DEPLOY_HABILITADO=true` (liga o job `implantar`), `AWS_ROLE_ARN`, `EC2_INSTANCE_ID`, `PORTAL_URL_BASE`,
     `SMTP_REMETENTE`.
   - Segredos: `POSTGRES_PASSWORD`, `CLINICA_APP_SENHA`, `ADMIN_EMAIL`, `ADMIN_SENHA_INICIAL`, `DEMO_SENHA`, `SMTP_HOST`,
     `SMTP_USUARIO`, `SMTP_SENHA` (Brevo), `MEDIATR_LICENSE_KEY` (opcional).
8. **Primeiro deploy:** `Actions → Deploy → Run workflow` (ou push na `main` com o CI verde). Depois, o seed de demonstração:
   pelo Session Manager, `cd /opt/clinica/deploy && docker compose --env-file .env -f docker-compose.prod.yml run --rm --no-deps api --seed-demo`.
9. **Smoke manual** pela URL `https://<distribuição>`: login interno, recarga com sessão ativa, cadastro no portal com e-mail real e
   marcação de turno (roteiro em `docs/demonstracao.md`).

## Operação

- Logs: `docker compose --env-file .env -f docker-compose.prod.yml logs -f api` (driver `json-file`, 10 MB × 5 arquivos).
- Limitação conhecida: o `.env` viaja no comando do SSM (visível no histórico do Run Command e no CloudTrail para administradores
  da conta). Aceito para a demonstração; um ambiente real usaria o Parameter Store (`SecureString`).
- Sem backup (DT-43): o ambiente se recria com o migrator e o `--seed-demo`.
