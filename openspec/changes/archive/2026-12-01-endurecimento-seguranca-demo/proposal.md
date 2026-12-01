## Why

A Fase 4 do roadmap (TDD §22.6) fecha as lacunas transversais antes do deploy. Esta change (4a) cobre a parte de código e de verificação: autorização, auditoria, cabeçalhos de segurança, acessibilidade/usabilidade e o seed de demonstração. As imagens, o compose de produção e o `deploy.yml` ficam na change 4b.

Verificado no código: a matriz de autorização (§13.2) é implementada por 8 policies e testada por endpoint em testes dispersos, sem uma verificação que cubra todas as células ❌ nem os guards do frontend; a API não envia nenhum cabeçalho de segurança (só o Nginx de produção os enviaria, e ele só existe na 4b); o `AcaoAuditoria.Estorno` descrito no TDD §13.4 não é gravado por nenhum código; não existe `--seed-demo` (só o administrador inicial); RNF-04 (marcar turno em ≤ 3 telas) e a acessibilidade básica nunca foram medidos de forma automatizada.

## What Changes

- **Matriz de autorização:** teste de integração dirigido por tabela que percorre todos os endpoints de `/api/v1` e confirma 401 sem sessão e 403 para cada perfil não permitido, e um teste que falha se um endpoint novo não declarar policy nem `AllowAnonymous`. Os guards do frontend são conferidos contra a mesma matriz.
- **Auditoria:** teste de cobertura das entidades do TDD §13.4 e correção para que o estorno de cobrança grave `Estorno`; leitura de ficha e prontuário continua marcada.
- **Cabeçalhos de segurança:** middleware da API com `X-Content-Type-Options`, `Referrer-Policy`, `X-Frame-Options: DENY` e `Cache-Control: no-store` nas respostas de `/api`; política de CSP da SPA definida e validada no servidor de desenvolvimento e por E2E sem violações (a 4b a reutiliza no `nginx.conf`).
- **Acessibilidade e usabilidade:** verificação automatizada com axe nas telas principais e E2E que mede marcar turno em ≤ 3 telas e controles a 1 clique do início (RNF-04).
- **Seed de demonstração:** comando `--seed-demo` idempotente, só com dados fictícios, cobrindo todos os status de turno, controle e cobrança, e um roteiro da demonstração em `docs/`.

Fora desta change: Dockerfiles de produção, `deploy/`, `nginx.conf`, `deploy.yml` e o ensaio com limites de memória (4b); Fase 5 (AWS); mudanças de regra de negócio, de API pública ou de dados.

## Capabilities

### New Capabilities
- `matriz-autorizacao`: cobertura completa da matriz perfil × recurso (§13.2) na API e nos guards.
- `cabecalhos-seguranca`: cabeçalhos de resposta e política de CSP (DT-22).
- `dados-demonstracao`: seed `--seed-demo` e roteiro da demonstração (DT-43).
- `usabilidade-basica`: acessibilidade verificada e RNF-04 medido.

### Modified Capabilities
- `auditoria`: cobertura das entidades auditadas e registro de `Estorno`.

## Impact

- Backend: `Clinica.Api` (middleware de cabeçalhos, argumento `--seed-demo`), `Clinica.Infrastructure/Seed`, `Clinica.Infrastructure/Auditoria`; testes de integração novos.
- Frontend: `angular.json` (cabeçalhos do servidor de desenvolvimento), E2E novos (acessibilidade, RNF-04, CSP), possível `@axe-core/playwright` como dependência de desenvolvimento.
- Docs: `docs/demonstracao.md` (roteiro) e TDD §13.5 e §22.6.
- Banco: sem migration; o seed só insere linhas.
- Rastreabilidade: RNF-01, RNF-03, RNF-04, RNF-09; DT-19, DT-22, DT-30, DT-43; TDD §13.2, §13.4, §13.5, §22.6.
