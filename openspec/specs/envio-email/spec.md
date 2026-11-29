# envio-email Specification

## Purpose
Enviar os e-mails transacionais do portal (confirmação de conta, aviso de conta existente e redefinição de senha) por SMTP configurável, sem que uma falha de envio altere as respostas da API.

## Requirements

### Requirement: E-mails transacionais em pt-BR com links da SPA
O sistema SHALL enviar por SMTP os e-mails de confirmação de conta, de aviso "você já possui conta" e de redefinição de senha, em pt-BR, com links absolutos para a SPA montados a partir da URL base configurada. O conteúdo MUST NOT incluir a senha nem dados do cadastro do paciente. Origem: RF-21, RF-24, CMP-11, DT-24.

#### Scenario: Link de confirmação
- **WHEN** uma conta nova é criada pelo portal no ambiente local
- **THEN** o Mailpit recebe um e-mail para o endereço informado com um link `<url base>/portal/confirmar?...`

#### Scenario: Link de redefinição
- **WHEN** é solicitada a recuperação de senha de uma conta ativa
- **THEN** o e-mail contém um link `<url base>/redefinir-senha?...`

### Requirement: Falha de envio não altera a resposta
Quando o servidor SMTP falha ou não responde em 10 segundos, o sistema SHALL registrar a falha em log, sem o conteúdo do e-mail nem o token, e SHALL manter a mesma resposta do endpoint. Origem: RN-13, TDD §16.

#### Scenario: SMTP indisponível
- **WHEN** o servidor SMTP está fora do ar e alguém cria uma conta pelo portal
- **THEN** a resposta é 202, a falha aparece no log com o `correlationId` e o usuário pode solicitar de novo
