# inicio-painel Specification

## Purpose
TBD - created by archiving change redesign-inicio-base. Update Purpose after archive.

## Requirements

### Requirement: Boas-vindas no início
O `/app/inicio` SHALL ter o título "Início" como `h1`, visualmente oculto e disponível a leitores de tela, e um banner de boas-vindas com a saudação e o nome do usuário (título visível da página) e uma frase da clínica, sem depender de imagem. A barra superior da área interna SHALL mostrar o perfil do usuário apenas quando ele for diferente do nome exibido. Origem: DT-50, RNF-04.

#### Scenario: Saudação
- **WHEN** um usuário interno autenticado abre `/app/inicio`
- **THEN** a página tem o `h1` "Início" (só para leitores de tela) e mostra o banner com o nome do usuário como título visível

#### Scenario: Nome igual ao perfil
- **WHEN** o nome do usuário é igual ao rótulo do seu perfil
- **THEN** a barra superior mostra o texto uma única vez

### Requirement: Atalhos por perfil
O início SHALL mostrar atalhos em cartões para as áreas do menu permitidas ao perfil do usuário, agrupados em "Operação" e "Administração" quando houver itens nos dois grupos, cada um com ícone decorativo, rótulo, descrição curta e destino igual ao do item do menu, sem mostrar áreas fora do perfil. Origem: DT-50, RNF-09.

#### Scenario: Recepção
- **WHEN** um usuário de Recepção abre o início
- **THEN** vê atalhos para Pacientes, Agenda, Controles, Cobranças e Caixa e não vê Usuários nem Relatórios

#### Scenario: Administrador
- **WHEN** o Administrador abre o início
- **THEN** os atalhos de Usuários, Médicos, Tipos de atendimento e Parâmetros aparecem sob o título "Administração", separados dos de operação

#### Scenario: Navegação por teclado
- **WHEN** o usuário percorre os atalhos com Tab
- **THEN** cada atalho recebe foco visível e é anunciado pelo rótulo, com o ícone ignorado por leitores de tela

#### Scenario: Tela de 360 px
- **WHEN** o início é aberto em 360 px de largura
- **THEN** os cartões ocupam uma coluna, têm alvo de pelo menos 44 px e a página não rola na horizontal

### Requirement: Blocos de trabalho por perfil
O início SHALL continuar mostrando os turnos de hoje ao Médico, os indicadores dos controles ao Administrador e a lista de trabalho à Recepção, apresentados em cartões, sem mudar seus dados nem regras. Origem: RF-20, RF-35.

#### Scenario: Médico
- **WHEN** um Médico abre o início
- **THEN** vê o cartão "Seus turnos de hoje" com os turnos do dia e o acesso ao prontuário

#### Scenario: Administrador
- **WHEN** um Administrador abre o início
- **THEN** vê o cartão de acompanhamento dos controles
