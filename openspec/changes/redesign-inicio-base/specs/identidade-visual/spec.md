## ADDED Requirements

### Requirement: Cabeçalho de página padronizado
As telas da área interna SHALL abrir com um cabeçalho de página com o título em `h1` (Manrope), subtítulo opcional e área opcional para ação principal, com a mesma hierarquia em todas as telas que o adotam. Origem: DT-50, RNF-09.

#### Scenario: Tela de busca de pacientes
- **WHEN** `/app/pacientes` é aberto
- **THEN** o título "Pacientes" é o único `h1` da página e a ação "Novo paciente" aparece no cabeçalho

### Requirement: Link com aparência de botão
Links de navegação que funcionam como ação SHALL ter a aparência e o alvo mínimo de 44 px dos botões, nas variantes primária, secundária e fantasma, mantendo o papel `link` e o destino. Origem: DT-50, RNF-05.

#### Scenario: Novo paciente
- **WHEN** a tela de pacientes mostra "Novo paciente"
- **THEN** é um link com aparência de botão primário, altura mínima de 44 px e destino `/app/pacientes/novo`

#### Scenario: Cancelar no formulário
- **WHEN** o formulário de paciente mostra "Cancelar"
- **THEN** é um link com aparência de botão secundário que volta à busca

### Requirement: Cartão de conteúdo
Blocos de conteúdo agrupado SHALL usar a superfície de cartão (fundo `superficie`, borda, `rounded-cartao` e sombra suave), com título de seção (`h2`) quando houver. Origem: DT-50.

#### Scenario: Bloco do início
- **WHEN** o início mostra os turnos do Médico
- **THEN** o bloco aparece em um cartão com título de seção `h2`
