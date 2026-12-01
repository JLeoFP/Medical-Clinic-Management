# cabecalhos-seguranca Specification

## Purpose
Definir os cabeçalhos de segurança das respostas da API e a política de CSP da SPA, validada sem violações, para o deploy reutilizar a mesma política.

## Requirements

### Requirement: Cabeçalhos nas respostas da API
Toda resposta de `/api` SHALL incluir `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer` e `X-Frame-Options: DENY`, e as respostas com dados de usuário SHALL incluir `Cache-Control: no-store`. Origem: DT-22, TDD §13.5.

#### Scenario: Resposta de sucesso
- **WHEN** um cliente autenticado chama `GET /api/v1/auth/me`
- **THEN** a resposta traz os três cabeçalhos e `Cache-Control: no-store`

#### Scenario: Resposta de erro
- **WHEN** a API responde 401, 403, 404 ou 422
- **THEN** os mesmos cabeçalhos estão presentes

### Requirement: Política de CSP da SPA
A SPA SHALL funcionar sob uma política `Content-Security-Policy` que restringe scripts, conexões, imagens, fontes e `frame-ancestors` à própria origem, permitindo apenas os estilos inline de que o Angular precisa, e a política SHALL ser definida em um único lugar para o servidor de desenvolvimento e o Nginx de produção. Origem: DT-22, TDD §13.5.

#### Scenario: Navegação sob CSP
- **WHEN** o E2E percorre login, início, pacientes, agenda, cobranças e portal com a política aplicada
- **THEN** o navegador não registra nenhuma violação de CSP

#### Scenario: Script de terceiros
- **WHEN** a página tenta carregar um script de outra origem
- **THEN** a política o bloqueia

### Requirement: CSP do Nginx derivada de csp.json
A `Content-Security-Policy` enviada pelo Nginx SHALL ser gerada no build da imagem `web` a partir de `frontend/csp.json`, e uma verificação automatizada SHALL falhar se a política servida divergir do arquivo. Origem: DT-22, TDD §13.5.

#### Scenario: Política alterada
- **WHEN** uma diretiva muda em `csp.json` e a imagem é reconstruída
- **THEN** o Nginx serve a nova política sem edição manual de `nginx.conf`

#### Scenario: Divergência
- **WHEN** a política servida difere de `csp.json`
- **THEN** o teste do gerador ou o E2E de CSP falha
