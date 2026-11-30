## ADDED Requirements

### Requirement: Menu lateral escuro com marca
A área interna SHALL exibir a navegação em um menu lateral escuro (30 % da paleta), com a marca "Clínica Médica Futura" no topo, um ícone e um rótulo por item e o botão "Sair" no rodapé. O item da rota atual SHALL se distinguir por fundo, indicador e `aria-current="page"`, sem depender só da cor, e o texto do menu SHALL ter contraste de pelo menos 4,5:1. Origem: DT-50, RNF-04, RNF-09.

#### Scenario: Item ativo
- **WHEN** o usuário está em `/app/pacientes`
- **THEN** o item "Pacientes" aparece destacado com `aria-current="page"` e os demais não

#### Scenario: Itens por perfil
- **WHEN** um usuário de Recepção abre `/app`
- **THEN** o menu mostra apenas os itens permitidos a esse perfil, os mesmos da navegação anterior

#### Scenario: Ícones decorativos
- **WHEN** o menu é lido por leitor de tela
- **THEN** os ícones são ignorados (`aria-hidden`) e cada item é anunciado pelo rótulo

### Requirement: Menu como gaveta em telas estreitas
Abaixo de 768 px o menu lateral SHALL ficar oculto e abrir como gaveta por um botão "Menu" com área de toque de pelo menos 44 px. A gaveta SHALL fechar com Esc, ao navegar ou ao tocar fora dela, e devolver o foco ao botão. A página SHALL NOT rolar na horizontal a partir de 360 px. Origem: RNF-05, RNF-09.

#### Scenario: Abrir e fechar
- **WHEN** o usuário toca em "Menu" em 360 px e depois pressiona Esc
- **THEN** a gaveta abre com `aria-expanded="true"`, fecha ao Esc e o foco volta ao botão "Menu"

#### Scenario: Navegar pela gaveta
- **WHEN** o usuário toca em um item da gaveta
- **THEN** a SPA navega para a rota e a gaveta fecha

#### Scenario: Tela larga
- **WHEN** a largura é de 768 px ou mais
- **THEN** o menu é fixo, visível, e o botão "Menu" não é exibido
