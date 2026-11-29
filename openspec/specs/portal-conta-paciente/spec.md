# portal-conta-paciente Specification

## Purpose
Permitir que o paciente crie e confirme sua conta no portal, seja vinculado por e-mail ao cadastro da clínica ou se cadastre, sem que o portal revele quais e-mails ou CPFs já estão cadastrados.

## Requirements

### Requirement: Criação de conta sem enumeração
O sistema SHALL aceitar, sem autenticação, e-mail e senha em `POST /api/v1/portal/cadastro` (API-06) e SHALL responder sempre 202 com o mesmo corpo, exista ou não conta ou paciente com o e-mail. A senha segue a política de senha vigente; formato inválido → 400. Origem: RF-21, RN-13, DT-44.

#### Scenario: E-mail sem conta
- **WHEN** alguém envia um e-mail que não tem conta e uma senha válida
- **THEN** a resposta é 202, é criada uma conta com perfil Paciente e e-mail não confirmado, e um e-mail com link de confirmação é enviado

#### Scenario: E-mail com conta confirmada
- **WHEN** alguém envia um e-mail que já tem conta confirmada
- **THEN** a resposta é 202 com o mesmo corpo, nenhuma conta é criada e o e-mail recebe o aviso "você já possui conta" com link de recuperação de senha

#### Scenario: E-mail com conta ainda não confirmada
- **WHEN** alguém envia um e-mail cuja conta ainda não foi confirmada
- **THEN** a resposta é 202 com o mesmo corpo, nenhuma segunda conta é criada, a senha da conta passa a ser a última informada, os links de confirmação anteriores deixam de valer e um novo link é enviado

#### Scenario: Senha fraca
- **WHEN** a senha tem menos de 8 caracteres ou não tem letra e número
- **THEN** a resposta é 400 com o erro no campo `senha`, igual para qualquer e-mail

### Requirement: Confirmação de e-mail e vínculo
O sistema SHALL confirmar o e-mail em `POST /api/v1/portal/cadastro/confirmar` (API-47) com o token do link, válido por 24 h. Após confirmar, SHALL vincular a conta ao paciente com o mesmo e-mail que ainda não tem conta e responder `cadastroPendente: false`; sem esse paciente, SHALL responder `cadastroPendente: true`. O vínculo só ocorre após a confirmação. Origem: RF-21, RN-14.

#### Scenario: Paciente já cadastrado pela clínica
- **WHEN** Ana, cadastrada pela recepção com "ana@exemplo.com", confirma a conta criada com esse e-mail
- **THEN** a resposta é 200 com `cadastroPendente: false` e a conta fica vinculada ao cadastro de Ana

#### Scenario: Sem cadastro prévio
- **WHEN** Bruno, sem cadastro na clínica, confirma a conta
- **THEN** a resposta é 200 com `cadastroPendente: true` e nenhum paciente é criado

#### Scenario: Token inválido ou vencido
- **WHEN** o token não confere ou tem mais de 24 h
- **THEN** a resposta é 400 com code `portal.link_invalido` e o e-mail continua não confirmado

#### Scenario: Conta não confirmada não entra
- **WHEN** uma conta Paciente não confirmada tenta fazer login com a senha correta
- **THEN** a resposta é o mesmo 401 genérico de credenciais inválidas

### Requirement: Autocadastro com cadastro pendente
O sistema SHALL permitir que a conta Paciente com cadastro pendente envie os dados do RF-01 em `POST /api/v1/portal/meu-cadastro` (API-48). O e-mail do paciente MUST ser o da conta e não vem do corpo. O sistema SHALL criar o paciente com origem `Portal` e vinculá-lo à conta. Origem: RF-21, RN-16.

#### Scenario: Autocadastro válido
- **WHEN** Bruno, com cadastro pendente, envia dados válidos e um CPF livre
- **THEN** a resposta é 201, o paciente é criado com origem `Portal` e o e-mail da conta, e a sessão passa a ter `cadastroPendente: false` e `pacienteId`

#### Scenario: CPF ou e-mail já cadastrado
- **WHEN** os dados enviados usam um CPF de outro paciente, ou o e-mail da conta passou a pertencer a outro paciente
- **THEN** a resposta é 422 com code `portal.cadastro_nao_concluido` e uma mensagem genérica orientando procurar a recepção, sem identificar o cadastro existente nem o dado duplicado

#### Scenario: Conta já vinculada
- **WHEN** uma conta Paciente já vinculada chama API-48
- **THEN** a resposta é 409 e nenhum paciente é criado

#### Scenario: Perfil interno
- **WHEN** um usuário Administrador, Médico ou Recepção chama API-48
- **THEN** a resposta é 403

### Requirement: Sincronização da conta ao cadastrar ou alterar o e-mail do paciente
Quando Administrador ou Recepção cadastra um paciente (API-12) ou altera o e-mail de um paciente (API-14), o sistema SHALL, na mesma transação, atualizar o e-mail de login da conta vinculada (revogando suas sessões) ou, se o paciente não tem conta, vincular a conta Paciente confirmada e com cadastro pendente que usa esse e-mail. O paciente MUST NOT alterar o próprio e-mail pelo portal. Origem: RN-14, RN-17, CMP-02.

#### Scenario: Paciente com conta
- **WHEN** a Recepção altera o e-mail de Ana, que tem conta vinculada, para "ana.souza@exemplo.com"
- **THEN** Ana passa a entrar no portal com "ana.souza@exemplo.com" e não entra mais com o e-mail antigo

#### Scenario: Conta pendente com o novo e-mail
- **WHEN** existe conta confirmada e pendente "outro@exemplo.com" e a Recepção altera para esse e-mail o paciente com CPF 123.456.789-00, que não tem conta
- **THEN** a conta fica vinculada a esse paciente e deixa de ter cadastro pendente

#### Scenario: Cadastro novo com e-mail de conta pendente
- **WHEN** existe a conta confirmada e pendente "bruno@exemplo.com" e a Recepção cadastra um paciente com esse e-mail
- **THEN** a conta fica vinculada ao novo paciente e deixa de ter cadastro pendente

#### Scenario: Novo e-mail usado por outra conta
- **WHEN** o paciente editado já tem conta e o novo e-mail pertence a outra conta
- **THEN** a resposta é 409 com code `paciente.email_duplicado` e nada é alterado
