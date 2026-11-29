# Spec Delta

## MODIFIED Requirements

### Requirement: Login interno por e-mail e senha
O sistema SHALL autenticar usuários ativos por e-mail e senha (API-01), criar uma sessão no servidor e entregar um cookie de sessão `HttpOnly`, `Secure`, `SameSite=Strict`, sem `Domain`, que leva apenas a chave da sessão. A resposta MUST conter id, nome, perfis, `pacienteId`/`medicoId` quando aplicável e `cadastroPendente`. Contas com perfil Paciente MUST ter o e-mail confirmado para entrar; a recusa usa o mesmo 401 genérico. Origem: RF-21, RF-36, RN-13, RNF-02, DT-44, DT-45.

#### Scenario: Credenciais válidas
- **WHEN** um usuário ativo envia e-mail e senha corretos com token anti-CSRF válido
- **THEN** a API responde 200 com os dados do usuário, define o cookie de sessão e emite um novo token anti-CSRF

#### Scenario: Credenciais inválidas
- **WHEN** o e-mail ou a senha estão incorretos
- **THEN** a API responde 401 com ProblemDetails e nenhuma sessão é criada

#### Scenario: Usuário desativado
- **WHEN** um usuário com `ativo = false` informa credenciais corretas
- **THEN** a API responde 401 e nenhuma sessão é criada

#### Scenario: Paciente vinculado
- **WHEN** um paciente com conta confirmada e vinculada entra
- **THEN** a resposta e a sessão (API-02) trazem o `pacienteId` do cadastro e `cadastroPendente: false`

#### Scenario: Paciente com cadastro pendente
- **WHEN** uma conta Paciente confirmada e ainda sem paciente entra
- **THEN** a resposta e a sessão trazem `pacienteId: null` e `cadastroPendente: true`

#### Scenario: Paciente sem e-mail confirmado
- **WHEN** uma conta Paciente com e-mail não confirmado informa a senha correta
- **THEN** a API responde o mesmo 401 de credenciais inválidas e nenhuma sessão é criada

## ADDED Requirements

### Requirement: Limite de tentativas nos endpoints anônimos de acesso
O sistema SHALL limitar por endereço IP as requisições a login (API-01), esqueci-senha (API-04), redefinição (API-05), cadastro (API-06) e confirmação (API-47); acima do limite configurado SHALL responder 429 com ProblemDetails de code `seguranca.limite_excedido` e cabeçalho `Retry-After`, sem executar a operação. Origem: DT-22, RNF-02.

#### Scenario: Limite excedido
- **WHEN** o mesmo IP excede o limite de requisições de login na janela configurada
- **THEN** a requisição seguinte recebe 429 com code `seguranca.limite_excedido` e não é contada como falha de login da conta

#### Scenario: Demais endpoints não são limitados
- **WHEN** um usuário autenticado faz muitas chamadas a endpoints que não são de acesso
- **THEN** nenhuma recebe 429
