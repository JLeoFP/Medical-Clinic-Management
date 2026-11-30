## MODIFIED Requirements

### Requirement: Tela de login interno
A SPA SHALL oferecer `/entrar` e `/portal/entrar` com e-mail e senha e mensagens de erro em pt-BR, com a identidade visual da clínica (marca, tipografia, bordas de campo e aviso com ícone). Após o login, SHALL navegar pelo perfil: usuários internos para `/app/inicio` (ou para o `returnUrl` sob `/app`) e Paciente para `/portal/inicio` (ou para o `returnUrl` sob `/portal`), ou para `/portal/completar-cadastro` enquanto o cadastro estiver pendente. Origem: RF-21, RF-36, DT-47, DT-50.

#### Scenario: Login do administrador semeado
- **WHEN** o administrador informa credenciais válidas em `/entrar`
- **THEN** a SPA navega para `/app/inicio`

#### Scenario: Credenciais inválidas
- **WHEN** o login é rejeitado com 401
- **THEN** a SPA mostra mensagem em pt-BR com ícone e `role="alert"`, sem limpar o e-mail digitado

#### Scenario: Login do paciente
- **WHEN** um paciente vinculado entra por `/portal/entrar` ou por `/entrar`
- **THEN** a SPA navega para `/portal/inicio`

#### Scenario: Paciente com cadastro pendente
- **WHEN** uma conta com cadastro pendente entra
- **THEN** a SPA navega para `/portal/completar-cadastro`

#### Scenario: Login em tela de 360 px
- **WHEN** `/entrar` é aberto em 360 px de largura
- **THEN** o formulário cabe na tela sem rolagem horizontal e os campos e o botão têm pelo menos 44 px de altura

### Requirement: Layout e locale pt-BR
A área `/app` SHALL ter layout base carregado sob demanda e acessível (foco visível, contraste AA, navegação por teclado), com menu lateral e barra superior que identifica o usuário e seu perfil, e a SPA SHALL formatar datas `dd/MM/yyyy` e valores `R$ 0.000,00`. Origem: RNF-09, DT-26, DT-46, DT-50.

#### Scenario: Formatação
- **WHEN** a SPA exibe a data 2026-11-18 e o valor 1234.5
- **THEN** mostra `18/11/2026` e `R$ 1.234,50`

#### Scenario: Pular para o conteúdo
- **WHEN** o usuário navega por teclado e pressiona Tab no início da página
- **THEN** o primeiro foco é o link "Ir para o conteúdo", que leva ao `main`

#### Scenario: Usuário na barra superior
- **WHEN** um usuário autenticado abre `/app`
- **THEN** a barra superior mostra seu nome e perfil
