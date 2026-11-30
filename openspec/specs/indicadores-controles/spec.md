# indicadores-controles Specification

## Purpose

Dar à administração e à recepção uma visão rápida do acompanhamento dos controles futuros — quantos estão na janela, contatados, agendados e vencidos sem turno — para agir antes que o paciente se perca.

## Requirements

### Requirement: Contagens dos controles
O sistema SHALL devolver (API-22) a quantidade atual de controles com situação *Na janela*, *Contatado* e *Agendado* e a quantidade de vencidos sem turno, isto é, controles *Na janela* ou *Contatado* com data prevista anterior a hoje no fuso da clínica (mesma regra de vencido da lista de trabalho). Controles *Pendente*, *Realizado* e *Cancelado* não entram. Origem: RF-35, RF-15.

#### Scenario: Contagens
- **WHEN** há 3 controles *Na janela* (1 com data prevista ontem), 2 *Contatado* (1 com data prevista ontem), 4 *Agendado*, 5 *Pendente* e 1 *Cancelado*
- **THEN** a resposta traz na janela 3, contatados 2, agendados 4 e vencidos sem turno 2

#### Scenario: Vencido hoje não conta
- **WHEN** um controle *Na janela* tem data prevista igual a hoje
- **THEN** ele conta em na janela e não em vencidos sem turno

#### Scenario: Sem controles
- **WHEN** não há controles ativos
- **THEN** todas as contagens são 0

### Requirement: Acesso aos indicadores
O sistema SHALL permitir os indicadores a Administrador e Recepção; Médico e Paciente recebem 403 e pedidos sem sessão, 401. A resposta não contém dados de pacientes. Origem: RF-35, RNF-01, TDD §13.2.

#### Scenario: Médico tenta consultar
- **WHEN** um usuário Médico chama API-22
- **THEN** a resposta é 403

### Requirement: Indicadores no início do Administrador
A SPA SHALL mostrar em `/app/inicio` do Administrador os quatro indicadores com rótulo e número, destacando os vencidos com ícone e texto (não só cor), e um link para a consulta de controles. A Recepção continua vendo a lista de trabalho no início. Origem: RF-35, RNF-04, TDD §12.1.

#### Scenario: Administrador abre o início
- **WHEN** um Administrador entra em `/app/inicio`
- **THEN** vê os cartões "Na janela", "Contatados", "Agendados" e "Vencidos sem turno" com as contagens de API-22

#### Scenario: Falha ao carregar
- **WHEN** API-22 responde com erro
- **THEN** o início mostra a mensagem de erro no lugar dos cartões, sem números falsos
