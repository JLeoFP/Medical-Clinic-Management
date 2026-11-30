# cobrancas Specification

## Purpose
Calcular, registrar, consultar e estornar a cobrança de cada atendimento a partir da tarifa do tipo de atendimento e do meio de pagamento, sem nunca apagar registros financeiros.

## Requirements

### Requirement: Cálculo da cobrança
O sistema SHALL calcular o valor bruto como a tarifa vigente do tipo de atendimento do turno, o desconto como `bruto × percentual / 100` arredondado a 2 casas (meio-para-longe-do-zero) somente quando o meio de pagamento for `Dinheiro`, usando o percentual configurado pelo Administrador (padrão 10), e o valor final como `bruto − desconto`. Crédito e débito não têm desconto. Origem: RF-26, RF-27, RN-04, RN-05, RN-10.

#### Scenario: Pagamento em dinheiro
- **WHEN** a tarifa de "Consulta" é R$ 200,00, o percentual é 10 e o meio de pagamento é `Dinheiro`
- **THEN** o valor bruto é R$ 200,00, o desconto é R$ 20,00 e o valor final é R$ 180,00

#### Scenario: Pagamento com cartão
- **WHEN** a tarifa de "Consulta" é R$ 200,00 e o meio de pagamento é `Debito` ou `Credito`
- **THEN** o desconto é R$ 0,00 e o valor final é R$ 200,00

#### Scenario: Percentual alterado
- **WHEN** o Administrador altera o percentual de desconto para 15 e a tarifa é R$ 150,00 em dinheiro
- **THEN** o desconto é R$ 22,50 e o valor final é R$ 127,50

#### Scenario: Arredondamento
- **WHEN** a tarifa é R$ 99,95, o percentual é 10 e o meio é `Dinheiro`
- **THEN** o desconto é R$ 10,00 e o valor final é R$ 89,95

### Requirement: Prévia da cobrança
O sistema SHALL permitir a Administrador e Recepção consultar a prévia de uma cobrança informando turno e meio de pagamento (API-38), devolvendo bruto, percentual, desconto e final sem gravar nada. Turno inexistente responde 404; meio de pagamento inválido responde 400. Origem: RF-26, RF-27.

#### Scenario: Prévia sem gravação
- **WHEN** a Recepção pede a prévia de um turno de "Consulta" em dinheiro
- **THEN** a resposta traz bruto 200,00, percentual 10,00, desconto 20,00 e final 180,00, e nenhuma cobrança é criada

#### Scenario: Perfil sem permissão
- **WHEN** um Médico ou um Paciente pede uma prévia
- **THEN** a resposta é 403

### Requirement: Registro da cobrança
O sistema SHALL permitir a Administrador e Recepção registrar a cobrança de um turno com o meio de pagamento (`Credito`, `Debito` ou `Dinheiro`) (API-39), gravando paciente, médico e tipo do turno, valor bruto, percentual, desconto, valor final, data/hora e funcionário da sessão, e responder 201 com os valores calculados. O processamento do cartão ocorre fora do sistema. Origem: RF-26, RF-28, RN-06.

#### Scenario: Cobrança registrada
- **WHEN** a Recepção registra a cobrança em dinheiro de um turno de "Consulta" de R$ 200,00
- **THEN** a resposta é 201 com bruto 200,00, desconto 20,00 e final 180,00, e a cobrança guarda o funcionário e o instante do registro

#### Scenario: Turno inexistente
- **WHEN** a Recepção registra a cobrança de um turno que não existe
- **THEN** a resposta é 404

#### Scenario: Registro auditado
- **WHEN** uma cobrança é registrada
- **THEN** a auditoria guarda a criação com o usuário responsável

### Requirement: Uma cobrança ativa por turno
O sistema MUST manter no máximo uma cobrança não estornada por turno e MUST recusar a cobrança de turno `Cancelado`. Turnos `Agendado` (caso habitual: pagamento na recepção antes da consulta) e `Atendido` podem ser cobrados. Origem: RF-26, RF-28, PRD §9.3.

#### Scenario: Pagamento antes da consulta
- **WHEN** a Recepção cobra um turno `Agendado` e depois o Médico registra a evolução desse turno
- **THEN** a cobrança é aceita e continua ativa e inalterada quando o turno passa a `Atendido`

#### Scenario: Pagamento depois do atendimento
- **WHEN** a Recepção cobra um turno já `Atendido`
- **THEN** a cobrança é aceita

#### Scenario: Turno já cobrado
- **WHEN** a Recepção tenta registrar uma segunda cobrança para um turno com cobrança ativa
- **THEN** a resposta é 409 com `code` `cobranca.turno_ja_cobrado` e nada é gravado

#### Scenario: Cobrança concorrente
- **WHEN** duas requisições registram ao mesmo tempo a cobrança do mesmo turno
- **THEN** exatamente uma recebe 201 e a outra recebe 409 `cobranca.turno_ja_cobrado`

#### Scenario: Turno cancelado
- **WHEN** a Recepção tenta cobrar um turno `Cancelado`
- **THEN** a resposta é 422 com `code` `cobranca.turno_cancelado`

#### Scenario: Turno de cobrança estornada
- **WHEN** a única cobrança de um turno foi estornada e a Recepção registra uma nova
- **THEN** a nova cobrança é aceita

### Requirement: Valores preservados após mudança de tarifa
O sistema MUST guardar na cobrança o valor bruto e o percentual de desconto vigentes no instante do registro, de modo que alterar a tarifa ou o percentual depois não modifique cobranças já registradas. Origem: HU-10, RF-25, RF-27.

#### Scenario: Alterar tarifa
- **WHEN** a tarifa de "Controle" é R$ 150,00, uma cobrança é registrada e o Administrador altera a tarifa para R$ 170,00
- **THEN** novas cobranças de "Controle" usam R$ 170,00 e a cobrança já registrada mantém R$ 150,00

#### Scenario: Alterar percentual
- **WHEN** uma cobrança em dinheiro foi registrada com 10 % e o percentual passa a 15 %
- **THEN** a cobrança registrada continua com percentual 10,00 e o mesmo desconto

### Requirement: Cobranças do dia
O sistema SHALL listar para Administrador e Recepção, inclusive as estornadas, as cobranças registradas numa data local (`data`) ou as dos turnos que acontecem numa data (`turnosDaData`), qualquer que seja o dia do pagamento (API-50), ordenadas pelo registro. Informar os dois filtros ou nenhum é 400. Origem: RF-28, RF-29.

#### Scenario: Lista do dia
- **WHEN** a Recepção consulta as cobranças de hoje, com uma ativa e uma estornada
- **THEN** a resposta traz as duas, a estornada com justificativa, data/hora e usuário do estorno

#### Scenario: Pagamento antecipado
- **WHEN** a Recepção cobra hoje o turno de uma semana depois
- **THEN** a consulta por `data` de hoje traz a cobrança, a de `turnosDaData` do dia do turno também, e a consulta por `data` do dia do turno não traz nada

#### Scenario: Dia sem cobranças
- **WHEN** a Recepção consulta uma data sem cobranças
- **THEN** a resposta é 200 com lista vazia

### Requirement: Estorno com justificativa
O sistema SHALL permitir a Administrador e Recepção estornar uma cobrança ativa com justificativa obrigatória de até 500 caracteres (API-40), registrando instante e usuário do estorno, sem apagar a cobrança. Nenhuma cobrança MUST ser excluída fisicamente. Origem: RF-29, RN-11, DT-15.

#### Scenario: Estorno válido
- **WHEN** a Recepção estorna uma cobrança ativa com a justificativa "Valor lançado no turno errado"
- **THEN** a cobrança fica estornada com justificativa, instante e usuário, e continua consultável

#### Scenario: Sem justificativa
- **WHEN** a Recepção estorna sem justificativa
- **THEN** a resposta é 400 com erro no campo `justificativa`

#### Scenario: Cobrança já estornada
- **WHEN** a Recepção tenta estornar uma cobrança já estornada
- **THEN** a resposta é 422 com `code` `cobranca.ja_estornada`

#### Scenario: Estorno de dia já fechado
- **WHEN** a cobrança foi registrada num dia cujo caixa já foi fechado e o caixa de hoje está aberto
- **THEN** o estorno é aceito e entra no caixa de hoje

### Requirement: Tela de cobranças
A SPA SHALL oferecer a Administrador e Recepção a tela `/app/cobrancas` com os turnos de uma data (padrão hoje) e a situação de cobrança de cada um, permitindo cobrar (meio de pagamento, prévia e confirmação) e estornar (justificativa e confirmação), com mensagens claras para os erros da API e valores em reais no formato pt-BR. Origem: RF-26 a RF-29, HU-08.

#### Scenario: Cobrar em dinheiro
- **WHEN** a Recepção escolhe um turno não cobrado, seleciona "Dinheiro" e confirma após ver a prévia "R$ 200,00 − R$ 20,00 = R$ 180,00"
- **THEN** o turno passa a aparecer como cobrado com valor final R$ 180,00

#### Scenario: Turno cancelado ou já cobrado
- **WHEN** a lista mostra um turno `Cancelado` ou com cobrança ativa
- **THEN** a ação "Cobrar" não é oferecida para ele

#### Scenario: Pagamento antecipado
- **WHEN** a lista do dia do turno traz um turno pago em outro dia
- **THEN** ele aparece como "Cobrado", com o dia do pagamento, e a ação "Cobrar" não é oferecida

#### Scenario: Perfil sem acesso
- **WHEN** um Médico abre `/app/cobrancas`
- **THEN** a navegação não mostra o item e a SPA o leva a `/app/inicio`
