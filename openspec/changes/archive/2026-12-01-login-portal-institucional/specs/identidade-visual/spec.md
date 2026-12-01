## ADDED Requirements

### Requirement: Login do portal com painel institucional
A tela `/portal/entrar` SHALL exibir, a partir de telas largas (`lg`), um painel institucional ao lado do cartão de login com uma foto decorativa (ignorada por leitores de tela), o título "Cuidar de pessoas é o que nos move." e os blocos "Nossa missão", "Nossa visão" e "Nossos valores", cada um com ícone decorativo e texto. Em telas estreitas o painel SHALL ficar oculto, sem rolagem horizontal a partir de 360 px. O formulário SHALL vir antes do painel na ordem de leitura e de tabulação, e o único `h1` da tela continua sendo "Portal do paciente". O cartão do portal SHALL mostrar o subtítulo "Bem-vindo à sua área de atendimento.", o botão "Entrar" com a largura do cartão, os links de apoio centralizados e um divisor antes de "Acesso da clínica". Os textos do painel SHALL manter contraste mínimo de 4,5:1. As demais telas de autenticação não exibem o painel. Origem: RF-40, DT-52, RF-24, RNF-05, RNF-09.

#### Scenario: Portal em tela larga
- **WHEN** um visitante abre `/portal/entrar` em 1280 px
- **THEN** vê o painel com a foto, o título e os blocos de missão, visão e valores ao lado do cartão de login

#### Scenario: Portal em celular
- **WHEN** um visitante abre `/portal/entrar` em 360 px
- **THEN** vê só o cartão de login, sem o painel e sem rolagem horizontal

#### Scenario: Cartão do portal
- **WHEN** `/portal/entrar` é exibida
- **THEN** o cartão mostra o subtítulo de boas-vindas, o botão "Entrar" na largura do cartão e um divisor antes de "Acesso da clínica"

#### Scenario: Leitor de tela
- **WHEN** um leitor de tela percorre `/portal/entrar`
- **THEN** encontra primeiro o `h1` "Portal do paciente" e o formulário, depois os textos do painel, e não anuncia a foto nem os ícones

#### Scenario: Login da clínica sem painel
- **WHEN** um visitante abre `/entrar` ou `/recuperar-senha`
- **THEN** a tela não exibe o painel institucional nem o subtítulo do portal
