## ADDED Requirements

### Requirement: Cartão de autenticação
As telas de autenticação (`/entrar`, `/portal/entrar`, `/recuperar-senha` e `/redefinir-senha`) SHALL ser exibidas em um cartão central com a marca "Clínica Médica Futura", o título em `h1` e o conteúdo, com a mesma aparência (superfície, `rounded-cartao`, sombra suave e largura máxima de leitura) em todas. Origem: DT-47, DT-50, RNF-04.

#### Scenario: Recuperar senha
- **WHEN** `/recuperar-senha` é aberto
- **THEN** a tela mostra o mesmo cartão com a marca do login e o título "Recuperar senha" como único `h1`

#### Scenario: Link inválido
- **WHEN** `/redefinir-senha` é aberto com link expirado
- **THEN** o aviso de erro e o link "Solicitar novo link" aparecem no cartão de autenticação, com alvo mínimo de 44 px

## MODIFIED Requirements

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
