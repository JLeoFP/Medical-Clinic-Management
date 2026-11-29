# recuperacao-senha Specification

## Purpose
Permitir que qualquer usuário ativo redefina a senha esquecida por um link enviado ao e-mail da conta, válido por 1 hora e de uso único, sem revelar se o e-mail está cadastrado.

## Requirements

### Requirement: Solicitação de recuperação sem enumeração
O sistema SHALL aceitar, sem autenticação, um e-mail em `POST /api/v1/auth/esqueci-senha` (API-04) e SHALL responder sempre 202 com o mesmo corpo. O link de redefinição só é enviado quando o e-mail pertence a uma conta ativa. Origem: RF-24, RN-13.

#### Scenario: E-mail de conta ativa
- **WHEN** um paciente solicita a recuperação com o e-mail da sua conta
- **THEN** a resposta é 202 e o e-mail recebe um link para definir nova senha

#### Scenario: E-mail não cadastrado
- **WHEN** alguém solicita a recuperação com um e-mail sem conta
- **THEN** a resposta é 202 com o mesmo corpo e nenhum e-mail é enviado

#### Scenario: Conta desativada
- **WHEN** o e-mail pertence a um usuário desativado
- **THEN** a resposta é 202 com o mesmo corpo e nenhum e-mail é enviado

#### Scenario: Conta ainda não confirmada
- **WHEN** o e-mail pertence a uma conta cujo e-mail ainda não foi confirmado
- **THEN** a resposta é 202 com o mesmo corpo e nenhum e-mail é enviado, pois o caminho dessa conta é o link de confirmação

### Requirement: Redefinição por link de uso único
O sistema SHALL redefinir a senha em `POST /api/v1/auth/redefinir-senha` (API-05) com o identificador e o token do link e a nova senha, que segue a política de senha. O link MUST valer 1 hora e MUST ser rejeitado após o primeiro uso. A redefinição SHALL revogar as sessões abertas e encerrar o bloqueio por falhas. Origem: RF-24, RN-15, DT-44, DT-45.

#### Scenario: Redefinição válida
- **WHEN** o paciente usa o link dentro de 1 hora com uma senha válida
- **THEN** a resposta é 204, ele entra com a nova senha e não entra mais com a antiga

#### Scenario: Link reutilizado
- **WHEN** o mesmo link é usado uma segunda vez
- **THEN** a resposta é 400 com code `auth.link_invalido` e a mensagem informa que o link expirou ou já foi usado e que deve ser solicitado um novo

#### Scenario: Link vencido
- **WHEN** o link é usado mais de 1 hora depois de emitido
- **THEN** a resposta é 400 com code `auth.link_invalido`

#### Scenario: Sessões revogadas
- **WHEN** a senha é redefinida enquanto há uma sessão aberta da mesma conta
- **THEN** a próxima requisição dessa sessão recebe 401

#### Scenario: Senha fraca
- **WHEN** a nova senha não atende à política de senha
- **THEN** a resposta é 400 com o erro no campo `novaSenha` e o link continua válido
