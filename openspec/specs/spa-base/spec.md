# spa-base Specification

## Purpose
Definir o shell da SPA, a restauração de sessão ao recarregar, a tela de entrada, o tratamento de 401 e de erros e o locale pt-BR.

## Requirements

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

### Requirement: Sessão sobrevive ao recarregar
A SPA SHALL chamar API-02 na inicialização, antes de ativar as rotas, e restaurar o usuário no `AuthStore`; nenhum token fica acessível ao JavaScript. Origem: DT-45, RNF-02.

#### Scenario: Recarga com sessão ativa
- **WHEN** a página é recarregada com sessão válida
- **THEN** o usuário continua em `/app` sem novo login

#### Scenario: Recarga sem sessão
- **WHEN** a página `/app/inicio` é aberta sem sessão
- **THEN** a SPA redireciona para `/entrar` com `returnUrl`

### Requirement: Tratamento de 401 e erros da API
A SPA SHALL, ao receber 401 em uma chamada, limpar o `AuthStore` e levar ao login com `returnUrl`; e SHALL converter ProblemDetails em mensagens pt-BR, devolvendo erros de validação aos campos do formulário. A SPA SHALL enviar `X-XSRF-TOKEN` e `X-Correlation-Id` nas chamadas à API.

#### Scenario: Sessão expirada
- **WHEN** uma chamada retorna 401 com a SPA aberta
- **THEN** o usuário é levado a `/entrar`

#### Scenario: Erro de validação
- **WHEN** a API retorna 400 com `errors` por campo
- **THEN** cada mensagem aparece junto ao campo correspondente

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

### Requirement: Validadores de formulário compartilhados
A SPA SHALL fornecer validadores reutilizáveis de CPF, telefone e data não futura para os formulários das fases seguintes. Origem: DT-47.

#### Scenario: CPF inválido
- **WHEN** um CPF com dígito verificador incorreto é validado
- **THEN** o validador devolve erro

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

### Requirement: Telas de turnos no portal
A SPA SHALL oferecer ao Paciente, em `/portal/turnos`, a lista dos próprios turnos e, em `/portal/turnos/novo`, a marcação em passos (médico, tipo, data, horário livre, confirmação), utilizáveis a partir de 360 px e acessíveis por teclado e leitor de tela. Origem: RF-22, RNF-05, RNF-09, HU-06.

#### Scenario: Marcar um turno em 360 px
- **WHEN** o paciente, em viewport de 360 px, escolhe médico, tipo, data e horário e confirma
- **THEN** o turno aparece em "Meus turnos" sem rolagem horizontal

#### Scenario: Sem horários na data
- **WHEN** a data escolhida não tem horários livres ou está fora da janela
- **THEN** a SPA informa que não há horários e sugere outra data

#### Scenario: Horário ocupado
- **WHEN** a API responde 409 `turno.horario_ocupado` na confirmação
- **THEN** a SPA mantém o paciente na escolha de horário, recarrega os horários livres e informa que o horário foi reservado por outra pessoa

### Requirement: Cancelar e reprogramar turnos no portal
A SPA SHALL oferecer cancelar (com confirmação) e reprogramar nos turnos do Paciente somente quando a antecedência mínima permitir, e MUST exibir a orientação de contatar a clínica quando não permitir ou quando a API responder `turno.antecedencia_insuficiente`. Origem: RF-23, RN-08, HU-07.

#### Scenario: Cancelamento fora do prazo
- **WHEN** o turno está dentro da antecedência mínima
- **THEN** a SPA não oferece cancelar nem reprogramar e orienta a contatar a clínica; se a API responder 422 `turno.antecedencia_insuficiente`, mostra a mesma orientação

#### Scenario: Confirmação antes de cancelar
- **WHEN** o paciente aciona "Cancelar" em um turno
- **THEN** a SPA pede confirmação e só então chama a API

### Requirement: Entrada pela raiz da aplicação
A SPA SHALL tratar `/` e qualquer rota desconhecida como a porta de entrada pública: sem sessão, SHALL levar o visitante a `/portal/entrar`, onde ele pode entrar ou criar conta; com sessão, SHALL levá-lo ao início do seu perfil (`/app/inicio`, `/portal/inicio` ou `/portal/completar-cadastro`). `/portal/entrar` SHALL oferecer o link "Acesso da clínica" para `/entrar`. As rotas protegidas de `/app` sem sessão SHALL continuar redirecionando para `/entrar` com `returnUrl`. Origem: RF-21, RF-36, DT-04, DT-47.

#### Scenario: Visitante abre a raiz
- **WHEN** um visitante sem sessão abre `/`
- **THEN** a SPA mostra `/portal/entrar` com a opção "Ainda não tenho conta"

#### Scenario: Rota desconhecida
- **WHEN** um visitante sem sessão abre uma rota que não existe
- **THEN** a SPA o leva a `/portal/entrar`

#### Scenario: Usuário com sessão abre a raiz
- **WHEN** um usuário interno com sessão abre `/`
- **THEN** a SPA o leva a `/app/inicio`, e um paciente com sessão a `/portal/inicio`

#### Scenario: Pessoal da clínica chega ao seu login
- **WHEN** o pessoal da clínica abre `/portal/entrar` e escolhe "Acesso da clínica"
- **THEN** a SPA mostra `/entrar`

#### Scenario: Rota interna sem sessão
- **WHEN** um visitante sem sessão abre `/app/inicio`
- **THEN** a SPA o leva a `/entrar` preservando `returnUrl`
