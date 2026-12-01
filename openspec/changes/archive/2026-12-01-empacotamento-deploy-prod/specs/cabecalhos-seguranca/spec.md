## ADDED Requirements

### Requirement: CSP do Nginx derivada de csp.json
A `Content-Security-Policy` enviada pelo Nginx SHALL ser gerada no build da imagem `web` a partir de `frontend/csp.json`, e uma verificação automatizada SHALL falhar se a política servida divergir do arquivo. Origem: DT-22, TDD §13.5.

#### Scenario: Política alterada
- **WHEN** uma diretiva muda em `csp.json` e a imagem é reconstruída
- **THEN** o Nginx serve a nova política sem edição manual de `nginx.conf`

#### Scenario: Divergência
- **WHEN** a política servida difere de `csp.json`
- **THEN** o teste do gerador ou o E2E de CSP falha
