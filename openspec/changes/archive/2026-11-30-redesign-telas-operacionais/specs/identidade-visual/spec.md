## MODIFIED Requirements

### Requirement: Cabeçalho de página padronizado
Todas as telas da área interna SHALL abrir com um cabeçalho de página com o título em `h1` (Manrope), subtítulo opcional e área opcional para ação principal, com a mesma hierarquia em todas as telas. Origem: DT-50, RNF-09.

#### Scenario: Tela de busca de pacientes
- **WHEN** `/app/pacientes` é aberto
- **THEN** o título "Pacientes" é o único `h1` da página e a ação "Novo paciente" aparece no cabeçalho

#### Scenario: Telas operacionais e de administração
- **WHEN** qualquer tela de agenda, cobranças, caixa, relatórios, controles ou administração é aberta
- **THEN** o título da tela é o único `h1` da página e usa o mesmo estilo do cabeçalho padronizado

### Requirement: Link com aparência de botão
Links de navegação ou de download que funcionam como ação SHALL ter a aparência e o alvo mínimo de 44 px dos botões, nas variantes primária, secundária e fantasma, mantendo o papel `link` e o destino. Origem: DT-50, RNF-05.

#### Scenario: Novo paciente
- **WHEN** a tela de pacientes mostra "Novo paciente"
- **THEN** é um link com aparência de botão primário, altura mínima de 44 px e destino `/app/pacientes/novo`

#### Scenario: Cancelar no formulário
- **WHEN** o formulário de paciente mostra "Cancelar"
- **THEN** é um link com aparência de botão secundário que volta à busca

#### Scenario: Exportação de relatórios
- **WHEN** a tela de relatórios mostra "Exportar CSV" e "Exportar Excel"
- **THEN** são links com aparência de botão secundário, altura mínima de 44 px, com o mesmo destino de download de antes

### Requirement: Cartão de conteúdo
Blocos de conteúdo agrupado em qualquer tela da área interna SHALL usar a superfície de cartão (fundo `superficie`, borda, `rounded-cartao` e sombra suave), com título de seção (`h2`) quando houver. Origem: DT-50.

#### Scenario: Bloco do início
- **WHEN** o início mostra os turnos do Médico
- **THEN** o bloco aparece em um cartão com título de seção `h2`

#### Scenario: Resumo do caixa
- **WHEN** o caixa de um dia fechado é exibido
- **THEN** os totais aparecem em um cartão com título de seção `h2`, sem rolagem horizontal da página a partir de 360 px
