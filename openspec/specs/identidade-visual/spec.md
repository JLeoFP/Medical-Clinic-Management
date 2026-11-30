# identidade-visual Specification

## Purpose
Dar à interface da clínica uma identidade visual calma e confiável, com paleta 60/30/10 de acento teal clínico, contraste acessível e estados que não dependem só da cor.

## Requirements

### Requirement: Paleta 60/30/10
A SPA SHALL definir as cores em tokens de tema: 60 % neutros claros (fundo e superfícies), 30 % navegação e blocos de apoio (`menu`, `marca-50`) e 10 % acento teal (`marca-600`) para ações primárias, itens ativos e links. Origem: DT-50, RNF-04.

#### Scenario: Ação primária
- **WHEN** uma tela mostra o botão primário
- **THEN** ele usa o acento teal com texto branco e contraste mínimo de 4,5:1

#### Scenario: Pares de cor validados
- **WHEN** a suíte de testes avalia os pares de texto e fundo definidos nos tokens (texto/fundo, texto suave/superfície, branco/acento, `perigo`, `sucesso` e `aviso` sobre os respectivos fundos suaves, texto do menu sobre `menu`)
- **THEN** todos têm contraste de pelo menos 4,5:1

### Requirement: Contraste de controles de formulário
A SPA SHALL desenhar a borda de `input`, `select` e `textarea` com contraste mínimo de 3:1 contra o fundo, mantendo o foco visível de 3 px. Origem: RNF-09, TDD §12.3.

#### Scenario: Campo de texto
- **WHEN** um formulário exibe um campo de texto sobre a superfície branca
- **THEN** a borda do campo tem contraste de pelo menos 3:1 e o foco por teclado mostra o anel de acento teal

### Requirement: Estados com ícone e texto
Os avisos SHALL existir nos tipos erro, sucesso, aviso e informação, cada um com ícone, texto e fundo suave próprios, de modo que o estado não dependa só da cor, mantendo `role="alert"` para erro e `role="status"` para os demais e o anúncio por leitor de tela. Origem: DT-50, RNF-09.

#### Scenario: Erro
- **WHEN** uma tela mostra um aviso do tipo erro
- **THEN** ele exibe ícone e mensagem, tem `role="alert"` e é anunciado de forma assertiva

#### Scenario: Sucesso distinto do acento
- **WHEN** uma tela mostra um aviso de sucesso
- **THEN** ele traz ícone de confirmação e a mensagem, com `role="status"`

### Requirement: Alvos de toque e responsividade
Os botões SHALL ter altura mínima de 44 px e as tabelas SHALL rolar horizontalmente dentro do próprio contêiner em telas estreitas, sem rolagem horizontal da página a partir de 360 px. Origem: RNF-05.

#### Scenario: Tabela larga em tela de 360 px
- **WHEN** uma tabela com muitas colunas é exibida em 360 px de largura
- **THEN** a rolagem horizontal ocorre dentro da tabela e a página não rola na horizontal

### Requirement: Fonte local
A SPA SHALL carregar as fontes Manrope (títulos) e Inter (corpo) a partir dos próprios arquivos da aplicação, sem requisição a servidores de terceiros, com `system-ui` como alternativa. Origem: DT-50, RNF-01.

#### Scenario: Sem rede externa
- **WHEN** a SPA é carregada
- **THEN** nenhuma requisição de fonte vai a domínio diferente da própria origem

### Requirement: Valores numéricos alinhados
A SPA SHALL exibir valores monetários, quantidades e datas em colunas com algarismos de largura uniforme (tabulares), para que os números alinhem. Origem: DT-50, RNF-09.

#### Scenario: Coluna de valores
- **WHEN** uma tabela mostra valores em reais em várias linhas
- **THEN** as casas decimais ficam alinhadas verticalmente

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

### Requirement: Cabeçalho de página padronizado
Todas as telas da área interna e do portal do paciente SHALL abrir com um cabeçalho de página com o título em `h1` (Manrope), subtítulo opcional e área opcional para ação principal, com a mesma hierarquia em todas as telas. O `h1` SHALL aceitar foco programático, para telas de vários passos devolverem o foco ao título. Origem: DT-50, RNF-09.

#### Scenario: Tela de busca de pacientes
- **WHEN** `/app/pacientes` é aberto
- **THEN** o título "Pacientes" é o único `h1` da página e a ação "Novo paciente" aparece no cabeçalho

#### Scenario: Telas operacionais e de administração
- **WHEN** qualquer tela de agenda, cobranças, caixa, relatórios, controles ou administração é aberta
- **THEN** o título da tela é o único `h1` da página e usa o mesmo estilo do cabeçalho padronizado

#### Scenario: Telas do portal
- **WHEN** qualquer tela do portal do paciente é aberta
- **THEN** o título da tela é o único `h1` da página e usa o mesmo estilo do cabeçalho padronizado

#### Scenario: Troca de passo em Marcar turno
- **WHEN** o paciente avança ou volta um passo em "Marcar turno"
- **THEN** o foco vai para o título "Marcar turno"

### Requirement: Link com aparência de botão
Links de navegação ou de download que funcionam como ação, e links de apoio das telas de autenticação e do portal, SHALL ter o alvo mínimo de 44 px; os de ação SHALL ter a aparência dos botões, nas variantes primária, secundária e fantasma, mantendo o papel `link` e o destino. Origem: DT-50, RNF-05.

#### Scenario: Novo paciente
- **WHEN** a tela de pacientes mostra "Novo paciente"
- **THEN** é um link com aparência de botão primário, altura mínima de 44 px e destino `/app/pacientes/novo`

#### Scenario: Cancelar no formulário
- **WHEN** o formulário de paciente mostra "Cancelar"
- **THEN** é um link com aparência de botão secundário que volta à busca

#### Scenario: Exportação de relatórios
- **WHEN** a tela de relatórios mostra "Exportar CSV" e "Exportar Excel"
- **THEN** são links com aparência de botão secundário, altura mínima de 44 px, com o mesmo destino de download de antes

#### Scenario: Atalhos do início do portal
- **WHEN** o início do portal mostra "Marcar um turno" e "Meus turnos"
- **THEN** são links com aparência de botão (primário e secundário), altura mínima de 44 px e os mesmos destinos de antes

#### Scenario: Horários livres do portal
- **WHEN** o paciente vê os horários livres de uma data
- **THEN** cada horário tem altura mínima de 44 px e o escolhido mantém `aria-pressed="true"`

### Requirement: Cartão de conteúdo
Blocos de conteúdo agrupado em qualquer tela da área interna ou do portal SHALL usar a superfície de cartão (fundo `superficie`, borda, `rounded-cartao` e sombra suave), com título de seção (`h2`) quando houver, sem cartões aninhados. Origem: DT-50.

#### Scenario: Bloco do início
- **WHEN** o início mostra os turnos do Médico
- **THEN** o bloco aparece em um cartão com título de seção `h2`

#### Scenario: Resumo do caixa
- **WHEN** o caixa de um dia fechado é exibido
- **THEN** os totais aparecem em um cartão com título de seção `h2`, sem rolagem horizontal da página a partir de 360 px

#### Scenario: Próximo turno no portal
- **WHEN** o início do portal mostra o próximo turno
- **THEN** o bloco aparece em um cartão e a página não rola na horizontal a partir de 360 px

### Requirement: Cartão de autenticação
As telas de autenticação (`/entrar`, `/portal/entrar`, `/recuperar-senha` e `/redefinir-senha`) SHALL ser exibidas em um cartão central com a marca "Clínica Médica Futura", o título em `h1` e o conteúdo, com a mesma aparência (superfície, `rounded-cartao`, sombra suave e largura máxima de leitura) em todas. Origem: DT-47, DT-50, RNF-04.

#### Scenario: Recuperar senha
- **WHEN** `/recuperar-senha` é aberto
- **THEN** a tela mostra o mesmo cartão com a marca do login e o título "Recuperar senha" como único `h1`

#### Scenario: Link inválido
- **WHEN** `/redefinir-senha` é aberto com link expirado
- **THEN** o aviso de erro e o link "Solicitar novo link" aparecem no cartão de autenticação, com alvo mínimo de 44 px
