## ADDED Requirements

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
