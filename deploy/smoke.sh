#!/bin/sh
# Smoke test do ambiente (TDD §18.3): saúde, SPA com CSP, sessão e escrita sem token rejeitada.
# Uso: deploy/smoke.sh [URL_BASE]   (padrão: http://localhost)   Sai com código != 0 no primeiro desvio.
set -eu

BASE="${1:-http://localhost}"
BASE="${BASE%/}"
CABECALHOS="$(mktemp)"
trap 'rm -f "$CABECALHOS"' EXIT

falhar() {
  echo "FALHOU: $1" >&2
  exit 1
}

status() { curl -s -o /dev/null -w '%{http_code}' "$@"; }

[ "$(status "$BASE/health/ready")" = 200 ] || falhar "/health/ready não respondeu 200"
echo "ok  /health/ready 200"

curl -s -D "$CABECALHOS" -o /dev/null "$BASE/" || falhar "GET / sem resposta"
head -1 "$CABECALHOS" | grep -q ' 200' || falhar "GET / não respondeu 200"
grep -qi '^content-security-policy:' "$CABECALHOS" || falhar "GET / sem Content-Security-Policy"
grep -qi '^cache-control:.*no-cache' "$CABECALHOS" || falhar "GET / sem Cache-Control: no-cache"
echo "ok  SPA com CSP e no-cache"

# Sem sessão a API responde 204 (e emite os cookies anti-CSRF); com sessão, 200.
case "$(status "$BASE/api/v1/auth/sessao")" in
  200 | 204) ;;
  *) falhar "GET /api/v1/auth/sessao não respondeu 200/204" ;;
esac
echo "ok  /api/v1/auth/sessao 2xx"

# Escrita sem X-XSRF-TOKEN: a API deve recusar com 400 (DT-45), nunca aceitar. O login é anônimo, então a autorização não responde antes.
CORPO="$(curl -s -X POST -H 'Content-Type: application/json' -d '{"email":"smoke@exemplo.invalid","senha":"x"}' -w '\n%{http_code}' "$BASE/api/v1/auth/login")"
[ "$(printf '%s' "$CORPO" | tail -1)" = 400 ] || falhar "escrita sem token não respondeu 400"
printf '%s' "$CORPO" | grep -q 'seguranca.antiforgery_invalido' || falhar "escrita sem token sem o código seguranca.antiforgery_invalido"
echo "ok  escrita sem token → 400 seguranca.antiforgery_invalido"

echo "Smoke test concluído em $BASE"
