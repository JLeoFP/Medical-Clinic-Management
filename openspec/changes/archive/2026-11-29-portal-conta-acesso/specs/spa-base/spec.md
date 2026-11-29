# Spec Delta

## MODIFIED Requirements

### Requirement: Tela de login interno
A SPA SHALL oferecer `/entrar` e `/portal/entrar` com e-mail e senha e mensagens de erro em pt-BR. Após o login, SHALL navegar pelo perfil: usuários internos para `/app/inicio` (ou para o `returnUrl` sob `/app`) e Paciente para `/portal/inicio` (ou para o `returnUrl` sob `/portal`), ou para `/portal/completar-cadastro` enquanto o cadastro estiver pendente. Origem: RF-21, RF-36, DT-47.

#### Scenario: Login do administrador semeado
- **WHEN** o administrador informa credenciais válidas em `/entrar`
- **THEN** a SPA navega para `/app/inicio`

#### Scenario: Credenciais inválidas
- **WHEN** o login é rejeitado com 401
- **THEN** a SPA mostra mensagem em pt-BR sem limpar o e-mail digitado

#### Scenario: Login do paciente
- **WHEN** um paciente vinculado entra por `/portal/entrar` ou por `/entrar`
- **THEN** a SPA navega para `/portal/inicio`

#### Scenario: Paciente com cadastro pendente
- **WHEN** uma conta com cadastro pendente entra
- **THEN** a SPA navega para `/portal/completar-cadastro`

## ADDED Requirements

### Requirement: Área do portal separada por perfil
A SPA SHALL carregar sob demanda a área `/portal`, utilizável a partir de 360 px de largura e acessível, com as telas públicas de entrada, criação de conta e confirmação e as telas do Paciente. Paciente MUST NOT acessar `/app` e usuários internos MUST NOT acessar as telas do Paciente; cada um é levado ao início da própria área. Origem: DT-04, RNF-05, RNF-09.

#### Scenario: Paciente tenta abrir a área interna
- **WHEN** um paciente autenticado abre `/app/pacientes`
- **THEN** a SPA o leva a `/portal/inicio` sem chamar a API de pacientes

#### Scenario: Interno tenta abrir o portal
- **WHEN** a Recepção autenticada abre `/portal/inicio`
- **THEN** a SPA a leva a `/app/inicio`

#### Scenario: Portal sem sessão
- **WHEN** `/portal/inicio` é aberto sem sessão
- **THEN** a SPA redireciona para `/portal/entrar` com `returnUrl`

#### Scenario: Largura mínima
- **WHEN** as telas do portal são exibidas em 360 px de largura
- **THEN** nenhum conteúdo exige rolagem horizontal

### Requirement: Criação de conta e confirmação no portal
A SPA SHALL oferecer `/portal/cadastro` (e-mail, senha e confirmação da senha), mostrando após o envio a mesma mensagem genérica de "verifique seu e-mail" para qualquer e-mail, e `/portal/confirmar`, que envia o token do link e orienta o próximo passo. Origem: RF-21, RN-13, DT-44.

#### Scenario: Conta criada
- **WHEN** a pessoa envia e-mail e senha válidos em `/portal/cadastro`
- **THEN** a SPA mostra a mensagem genérica de verificação do e-mail, sem indicar se o e-mail já tinha conta

#### Scenario: Confirmação com cadastro pendente
- **WHEN** o link de confirmação é aberto e a API responde `cadastroPendente: true`
- **THEN** a SPA informa que o e-mail foi confirmado e que, ao entrar, será pedido o cadastro

#### Scenario: Link de confirmação inválido
- **WHEN** a API responde `portal.link_invalido`
- **THEN** a SPA informa que o link expirou ou é inválido e oferece criar a conta de novo

### Requirement: Completar cadastro no portal
Enquanto a sessão tiver `cadastroPendente: true`, a SPA SHALL levar o Paciente a `/portal/completar-cadastro`, com os campos do RF-01 exceto o e-mail, que é exibido apenas para leitura, e com os validadores compartilhados. Origem: RF-21, RN-16, RN-17.

#### Scenario: Cadastro concluído
- **WHEN** o paciente envia dados válidos e a API responde 201
- **THEN** a sessão é atualizada e a SPA navega para `/portal/inicio`

#### Scenario: Cadastro não concluído
- **WHEN** a API responde `portal.cadastro_nao_concluido`
- **THEN** a SPA mostra a mensagem genérica orientando procurar a recepção, sem destacar campo

### Requirement: Telas de recuperação de senha
A SPA SHALL oferecer as telas públicas `/recuperar-senha`, que mostra a mesma confirmação para qualquer e-mail, e `/redefinir-senha`, que lê o identificador e o token do link e pede nova senha e confirmação; ambas acessíveis a partir dos dois logins. Origem: RF-24, RN-13, RN-15.

#### Scenario: Solicitação enviada
- **WHEN** a pessoa informa um e-mail em `/recuperar-senha`
- **THEN** a SPA mostra a mesma mensagem de confirmação, exista ou não a conta

#### Scenario: Senha redefinida
- **WHEN** a nova senha é aceita
- **THEN** a SPA informa o sucesso e oferece entrar

#### Scenario: Link vencido ou usado
- **WHEN** a API responde `auth.link_invalido`
- **THEN** a SPA informa que o link expirou e oferece solicitar um novo
