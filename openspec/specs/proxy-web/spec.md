# proxy-web Specification

## Purpose
Definir o comportamento do Nginx que serve a SPA e faz proxy da API na mesma origem, atrás do CloudFront.

## Requirements

### Requirement: Fallback de rotas da SPA
O Nginx SHALL servir `index.html` para qualquer rota que não seja arquivo estático, `/api` ou `/health`. Origem: DT-41, TDD §18.2.

#### Scenario: Recarga em rota interna
- **WHEN** o navegador pede `/app/pacientes` diretamente
- **THEN** a resposta é 200 com o `index.html` da SPA

### Requirement: Cache por tipo de arquivo
Arquivos com hash do build SHALL ter cache longo e imutável, e `index.html` SHALL ter `Cache-Control: no-cache`. Origem: DT-41, TDD §18.2.

#### Scenario: Arquivo com hash
- **WHEN** o navegador pede `main-<hash>.js`
- **THEN** a resposta traz `Cache-Control` com `immutable`

#### Scenario: Página principal
- **WHEN** o navegador pede `/`
- **THEN** a resposta traz `Cache-Control: no-cache`

### Requirement: Proxy da API e da saúde
O Nginx SHALL encaminhar `/api/` e `/health` ao serviço `api`, preservando cookies e o cabeçalho `X-XSRF-TOKEN`, e SHALL informar o esquema HTTPS e o IP do cliente nos cabeçalhos `X-Forwarded-*`. Origem: DT-41, DT-45, TDD §13.5.

#### Scenario: Escrita com anti-CSRF
- **WHEN** o navegador faz login pelo Nginx com o token anti-CSRF
- **THEN** a API responde 200 e a sessão persiste na recarga

#### Scenario: Escrita sem token
- **WHEN** uma escrita chega sem `X-XSRF-TOKEN`
- **THEN** a resposta é 400 `seguranca.antiforgery_invalido`

### Requirement: Cabeçalhos de segurança da SPA
Toda resposta do Nginx para a SPA SHALL incluir `Content-Security-Policy`, `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer` e `X-Frame-Options: DENY`. Origem: DT-22, TDD §13.5.

#### Scenario: Página e arquivo estático
- **WHEN** o navegador pede `/` e um arquivo `.js`
- **THEN** ambas as respostas trazem os quatro cabeçalhos
