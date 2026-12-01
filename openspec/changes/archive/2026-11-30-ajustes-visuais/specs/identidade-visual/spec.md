## ADDED Requirements

### Requirement: Hierarquia do cabeçalho e das seções
O título de página (`h1`) SHALL ser maior que os títulos de seção (`h2`) a partir de `md`, e a ação principal do cabeçalho SHALL ficar alinhada à direita do título, quebrando abaixo dele em telas estreitas. Os `h2` de seção SHALL ter tamanho e peso próprios, distintos do `h1`, de modo que a hierarquia não dependa só do tamanho do texto. Origem: DT-50, RNF-09.

#### Scenario: Título e ação em tela larga
- **WHEN** uma tela com ação principal ("Novo paciente", "Novo usuário") é aberta em 1280 px
- **THEN** o título fica à esquerda e a ação à direita, na mesma linha, e o `h1` é maior que qualquer `h2` da página

#### Scenario: Tela de 360 px
- **WHEN** a mesma tela é aberta em 360 px
- **THEN** a ação passa para baixo do título, sem rolagem horizontal da página

### Requirement: Estados vazios
Listas e tabelas sem registros SHALL exibir um bloco de estado vazio com ícone decorativo e frase explicativa, sem o cabeçalho de colunas. Origem: DT-50, RNF-09.

#### Scenario: Agenda sem turnos
- **WHEN** a agenda de um dia sem turnos é exibida
- **THEN** a tela mostra o ícone e "Nenhum registro encontrado." no lugar da tabela, sem linha de cabeçalho de colunas

### Requirement: Ações destrutivas contornadas
Botões que iniciam uma ação destrutiva nas linhas e cartões ("Desativar", "Estornar", "Cancelar turno") SHALL usar a variante contornada (borda e texto na cor de perigo sobre fundo claro, com contraste de pelo menos 4,5:1), e o preenchimento na cor de perigo SHALL ficar reservado ao botão de confirmação do diálogo. Origem: DT-50, RNF-09.

#### Scenario: Linha de usuário
- **WHEN** a lista de usuários mostra "Editar" e "Desativar" em cada linha
- **THEN** "Desativar" tem borda e texto vermelhos sobre fundo claro, sem preenchimento vermelho

#### Scenario: Confirmação
- **WHEN** o usuário aciona "Desativar" e o diálogo de confirmação abre
- **THEN** o botão que confirma a desativação usa o preenchimento vermelho

## MODIFIED Requirements

### Requirement: Alvos de toque e responsividade
Os botões SHALL ter altura mínima de 44 px. Em telas estreitas (abaixo de `md`), as tabelas SHALL ser exibidas como linhas empilhadas em cartões, com o rótulo de cada coluna junto ao valor e as ações no fim do cartão, de modo que nenhuma coluna ou ação fique escondida por rolagem horizontal; de `md` em diante, SHALL ser exibida a tabela. Em ambos os casos a tabela SHALL manter a semântica de tabela para leitores de tela e não haver rolagem horizontal da página a partir de 360 px. Origem: RNF-05, RNF-09.

#### Scenario: Tabela larga em tela de 360 px
- **WHEN** uma tabela com muitas colunas é exibida em 360 px de largura
- **THEN** cada registro aparece como um cartão com todos os campos e ações visíveis e a página não rola na horizontal

#### Scenario: Ação de linha em celular
- **WHEN** a tela de cobranças é aberta em 360 px com um turno cobrável
- **THEN** o botão "Cobrar" aparece no cartão do turno, sem precisar de rolagem horizontal

#### Scenario: Tabela em tela larga
- **WHEN** a mesma tela é aberta em 1280 px
- **THEN** os registros aparecem em uma tabela com cabeçalhos de coluna e a ação na última coluna

#### Scenario: Leitor de tela
- **WHEN** um leitor de tela percorre uma tabela exibida como cartões
- **THEN** ela continua anunciada como tabela, com linhas e células associadas aos cabeçalhos

### Requirement: Cartão de autenticação
As telas de autenticação e de acesso público do portal (`/entrar`, `/portal/entrar`, `/portal/cadastro`, `/portal/confirmar`, `/recuperar-senha` e `/redefinir-senha`) SHALL ser exibidas em um cartão central com a marca "Clínica Médica Futura", o título em `h1` e o conteúdo, com a mesma aparência (superfície, `rounded-cartao`, sombra suave e largura máxima de leitura) em todas, e os botões de envio em largura total em 360 px. Origem: DT-47, DT-50, RNF-04.

#### Scenario: Recuperar senha
- **WHEN** `/recuperar-senha` é aberto
- **THEN** a tela mostra o mesmo cartão com a marca do login e o título "Recuperar senha" como único `h1`

#### Scenario: Link inválido
- **WHEN** `/redefinir-senha` é aberto com link expirado
- **THEN** o aviso de erro e o link "Solicitar novo link" aparecem no cartão de autenticação, com alvo mínimo de 44 px

#### Scenario: Criar conta
- **WHEN** `/portal/cadastro` é aberto
- **THEN** a tela usa o mesmo cartão e a marca de `/portal/entrar`, com o título "Criar conta" como único `h1` e o botão "Criar conta" em largura total em 360 px
