## ADDED Requirements

### Requirement: Origem real do cliente atrás do proxy
Quando habilitado por configuração, a API SHALL honrar `X-Forwarded-For` e `X-Forwarded-Proto` (limitado aos dois últimos saltos), de modo que o IP do cliente e o esquema HTTPS valham para o rate limiting, a auditoria e os cookies `__Host-`, e SHALL ignorar esses cabeçalhos quando desabilitado. Origem: DT-22, DT-41, TDD §13.5.

#### Scenario: Cliente atrás do Nginx e do CloudFront
- **WHEN** a requisição chega com `X-Forwarded-For: <cliente>, <borda>` e `X-Forwarded-Proto: https` e a opção está ligada
- **THEN** o IP registrado na auditoria é o do cliente e a API trata a requisição como HTTPS

#### Scenario: Opção desligada
- **WHEN** a opção está desligada e a requisição traz `X-Forwarded-For`
- **THEN** o IP registrado é o da conexão
