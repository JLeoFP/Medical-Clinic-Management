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
