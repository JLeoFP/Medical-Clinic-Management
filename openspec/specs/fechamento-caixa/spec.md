# fechamento-caixa Specification

## Purpose
Consolidar ao fim de cada dia as cobranças e os estornos da clínica num fechamento de caixa imutável, com totais por meio de pagamento, descontos e estornos, substituindo as planilhas manuais.

## Requirements

### Requirement: Geração do fechamento de caixa
O sistema SHALL permitir a Administrador e Recepção gerar o fechamento de caixa de uma data local do fuso da clínica (API-41), igual ou anterior a hoje, gravando os totais, o funcionário da sessão e o instante do fechamento, e vinculando a ele as cobranças registradas na data. Data futura responde 422 `caixa.data_futura`. Origem: RF-30, HU-09, DT-26.

#### Scenario: Fechamento de caixa diário
- **WHEN** hoje houve cobranças em dinheiro (final R$ 180,00), crédito (R$ 200,00) e débito (R$ 150,00) e a Recepção gera o fechamento do dia
- **THEN** a resposta é 201 com total em dinheiro 180,00, crédito 200,00, débito 150,00, descontos 20,00, estornos 0,00, total geral 530,00 e quantidade 3

#### Scenario: Dia sem cobranças
- **WHEN** a Recepção fecha o caixa de uma data sem cobranças
- **THEN** o fechamento é gravado com todos os totais em 0,00 e quantidade 0

#### Scenario: Data futura
- **WHEN** a Recepção tenta fechar o caixa de amanhã
- **THEN** a resposta é 422 com `code` `caixa.data_futura`

#### Scenario: Virada do dia no fuso da clínica
- **WHEN** uma cobrança é registrada às 23:30 de 2026-11-24 no horário de São Paulo (02:30 UTC de 2026-11-25)
- **THEN** ela entra no fechamento de 2026-11-24 e não no de 2026-11-25

#### Scenario: Perfil sem permissão
- **WHEN** um Médico ou um Paciente tenta gerar ou consultar um fechamento
- **THEN** a resposta é 403

### Requirement: Composição dos totais
Os totais por meio de pagamento, o total de descontos e a quantidade MUST somar as cobranças registradas na data, inclusive as estornadas depois; o total de estornos MUST somar o valor final das cobranças estornadas na data, qualquer que seja o dia de registro; e o total geral MUST ser `dinheiro + crédito + débito − estornos`. Origem: RF-30, RF-29, RN-11.

#### Scenario: Estorno no mesmo dia
- **WHEN** hoje foram registradas uma cobrança em débito de R$ 200,00 e outra em dinheiro de R$ 180,00, e a de débito foi estornada hoje
- **THEN** o fechamento mostra débito 200,00, dinheiro 180,00, estornos 200,00 e total geral 180,00

#### Scenario: Estorno de cobrança de dia anterior
- **WHEN** uma cobrança de R$ 150,00 do dia 24, já fechado, é estornada no dia 25
- **THEN** o fechamento do dia 24 não muda e o do dia 25 mostra estornos 150,00

### Requirement: Um fechamento por data
O sistema MUST aceitar um único fechamento por data; uma segunda tentativa, inclusive concorrente, MUST responder 409 `caixa.ja_fechado`. Um fechamento gravado não é alterado nem excluído (não há reabertura na v1). Origem: RF-30, DT-15.

#### Scenario: Fechamento repetido
- **WHEN** a Recepção tenta fechar de novo o caixa de uma data já fechada
- **THEN** a resposta é 409 com `code` `caixa.ja_fechado` e o fechamento original permanece

#### Scenario: Fechamento concorrente
- **WHEN** duas requisições fecham ao mesmo tempo o caixa da mesma data
- **THEN** exatamente uma recebe 201 e a outra recebe 409 `caixa.ja_fechado`

### Requirement: Operações recusadas com o caixa de hoje fechado
Enquanto o caixa da data local atual estiver fechado, o sistema MUST recusar com 422 `caixa.fechado` o registro de cobranças e o estorno, e nenhuma cobrança registrada ou estornada MUST ficar de fora do fechamento de sua data, mesmo com fechamento concorrente. Origem: RF-30, decisão do usuário (2026-11-30).

#### Scenario: Cobrança após o fechamento
- **WHEN** o caixa de hoje já foi fechado e a Recepção registra uma cobrança
- **THEN** a resposta é 422 com `code` `caixa.fechado` e nada é gravado

#### Scenario: Estorno após o fechamento
- **WHEN** o caixa de hoje já foi fechado e a Recepção estorna uma cobrança
- **THEN** a resposta é 422 com `code` `caixa.fechado` e a cobrança permanece ativa

#### Scenario: Cobrança concorrente ao fechamento
- **WHEN** uma cobrança é registrada ao mesmo tempo em que o caixa do dia é fechado
- **THEN** ou a cobrança entra no fechamento, ou é recusada com `caixa.fechado`; nunca fica gravada fora dele

### Requirement: Consulta de fechamento
O sistema SHALL permitir a Administrador e Recepção consultar o fechamento de uma data (API-42) com os mesmos totais, o funcionário e o instante do fechamento; data sem fechamento responde 404. Origem: RF-30.

#### Scenario: Fechamento existente
- **WHEN** a Recepção consulta o caixa de uma data fechada
- **THEN** a resposta traz os totais gravados, o nome do funcionário e o instante do fechamento

#### Scenario: Data não fechada
- **WHEN** a Recepção consulta uma data sem fechamento
- **THEN** a resposta é 404

### Requirement: Tela de caixa
A SPA SHALL oferecer a Administrador e Recepção a tela `/app/caixa`, que para uma data (padrão hoje) mostra o fechamento existente ou, se não houver, as cobranças do dia para conferência e a ação "Fechar caixa" com confirmação; depois de fechar, mostra os totais por meio, descontos, estornos e total geral em reais (pt-BR). Origem: RF-30, HU-09.

#### Scenario: Fechar o caixa
- **WHEN** a Recepção abre `/app/caixa` num dia aberto, confere as cobranças e confirma "Fechar caixa"
- **THEN** a tela passa a mostrar o fechamento com os totais e não oferece mais a ação

#### Scenario: Consultar dia anterior
- **WHEN** a Recepção escolhe uma data anterior já fechada
- **THEN** a tela mostra o fechamento gravado dessa data
