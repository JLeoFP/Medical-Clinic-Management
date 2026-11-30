# relatorios-faturamento Specification

## Purpose

Mostrar à administração o faturamento e os atendimentos da clínica por dia, semana e mês, com filtros e exportação, sem consolidação manual em planilhas.

## Requirements

### Requirement: Relatório de faturamento e atendimentos por período
O sistema SHALL devolver ao Administrador (API-43), para um intervalo de datas locais `de`–`ate` e um agrupamento `dia`, `semana` (iniciando na segunda-feira) ou `mes`, uma linha por período do intervalo, em ordem cronológica e inclusive períodos sem movimento, identificada pela data inicial do período, mais uma linha de totais do intervalo. Origem: RF-31, RF-32, HU-09.

#### Scenario: Agrupamento diário
- **WHEN** o Administrador consulta de 2026-11-23 a 2026-11-25 agrupado por dia
- **THEN** a resposta tem três linhas, de 2026-11-23, 2026-11-24 e 2026-11-25, e a linha de totais soma as três

#### Scenario: Agrupamento semanal
- **WHEN** o Administrador consulta de 2026-11-01 (domingo) a 2026-11-10 agrupado por semana
- **THEN** as linhas são das semanas iniciadas em 2026-10-26, 2026-11-02 e 2026-11-09, e cada uma soma apenas os dias dentro do intervalo pedido

#### Scenario: Agrupamento mensal
- **WHEN** o Administrador consulta de 2026-10-15 a 2026-11-30 agrupado por mês
- **THEN** as linhas são de 2026-10-01 e 2026-11-01, e a de outubro soma só de 15 a 31

#### Scenario: Período sem movimento
- **WHEN** um dia do intervalo não tem cobranças, estornos nem turnos atendidos
- **THEN** a linha do dia aparece com valores 0,00 e quantidades 0

### Requirement: Faturamento líquido de estornos
O sistema SHALL calcular por período o total cobrado (soma do valor final das cobranças registradas no período, inclusive as estornadas depois), o total de estornos (soma do valor final das cobranças estornadas no período, de qualquer dia de registro), o faturamento igual a cobrado menos estornos e a quantidade de cobranças registradas, pela mesma regra do fechamento de caixa. Origem: RF-31, RF-32, RF-30.

#### Scenario: Faturamento do dia
- **WHEN** em 2026-11-24 foram registradas cobranças de R$ 180,00 e R$ 200,00 e nenhuma foi estornada
- **THEN** a linha de 2026-11-24 tem cobrado 380,00, estornos 0,00, faturamento 380,00 e 2 cobranças

#### Scenario: Estorno em outro dia
- **WHEN** uma cobrança de R$ 200,00 registrada em 2026-11-24 é estornada em 2026-11-25
- **THEN** ela soma 200,00 em cobrado em 2026-11-24 e 200,00 em estornos em 2026-11-25, e o faturamento de 2026-11-25 desconta esse valor

#### Scenario: Coerência com o caixa
- **WHEN** o caixa de um dia foi fechado e o relatório diário é consultado sem filtros para esse dia
- **THEN** o faturamento da linha é igual ao total geral do fechamento e a quantidade é igual à do fechamento

### Requirement: Atendimentos e pacientes atendidos
O sistema SHALL contar por período os turnos com situação *Atendido* cujo início cai no período e os pacientes distintos desses turnos no período; turnos agendados ou cancelados não contam. Origem: RF-31, RF-32, TDD §8.7.

#### Scenario: Paciente com dois atendimentos
- **WHEN** na semana iniciada em 2026-11-23 a mesma paciente foi atendida na segunda e na quarta e outro paciente na sexta
- **THEN** a linha da semana tem 3 atendimentos e 2 pacientes atendidos

#### Scenario: Turno não atendido
- **WHEN** um turno do dia está *Agendado* ou *Cancelado*
- **THEN** ele não entra em atendimentos nem em pacientes atendidos

### Requirement: Datas no fuso da clínica
O sistema SHALL atribuir cobranças, estornos e turnos ao período pela data local do fuso da clínica (America/Sao_Paulo), e não pela data UTC. Origem: DT-26.

#### Scenario: Virada do dia
- **WHEN** uma cobrança é registrada às 23:30 de 2026-11-24 no horário de São Paulo (02:30 UTC de 2026-11-25)
- **THEN** ela entra na linha de 2026-11-24 e não na de 2026-11-25

### Requirement: Filtros por médico e tipo de atendimento
O sistema SHALL aceitar filtros opcionais por médico e por tipo de atendimento, aplicados juntos a cobranças, estornos e turnos atendidos pelo médico e pelo tipo gravados na cobrança e no turno. Origem: RF-33.

#### Scenario: Filtro por médico
- **WHEN** o Administrador filtra pela Dra. Ana num dia em que ela tem uma cobrança de R$ 180,00 e outro médico uma de R$ 200,00
- **THEN** a linha mostra cobrado 180,00 e conta apenas os atendimentos da Dra. Ana

#### Scenario: Filtros combinados
- **WHEN** o Administrador filtra pela Dra. Ana e pelo tipo "Consulta"
- **THEN** só entram cobranças, estornos e atendimentos que atendem aos dois filtros

### Requirement: Validação do período
O sistema SHALL recusar com 400 e erro de validação por campo um pedido sem `de` ou `ate`, com `de` posterior a `ate`, com intervalo maior que 366 dias ou com agrupamento fora de `dia`, `semana` e `mes`. Origem: TDD §10.

#### Scenario: Intervalo invertido
- **WHEN** o Administrador consulta com `de` 2026-11-30 e `ate` 2026-11-01
- **THEN** a resposta é 400 com erro no campo `ate`

#### Scenario: Intervalo longo demais
- **WHEN** o intervalo pedido tem 400 dias
- **THEN** a resposta é 400

### Requirement: Exportação CSV e Excel
O sistema SHALL exportar ao Administrador (API-44), com os mesmos parâmetros do relatório e `formato` `csv` ou `xlsx`, um arquivo para download com as mesmas linhas e totais exibidos. O CSV MUST usar UTF-8 com BOM, separador `;` e decimais com vírgula; formato inválido → 400. Origem: RF-34, HU-09, DT-29.

#### Scenario: Exportação
- **WHEN** o Administrador exporta o relatório mensal filtrado por médico em `csv`
- **THEN** baixa um arquivo `.csv` com cabeçalho, uma linha por mês e a linha de totais, com os mesmos valores da resposta de API-43 para os mesmos parâmetros

#### Scenario: Exportação em Excel
- **WHEN** o Administrador exporta em `xlsx`
- **THEN** baixa uma planilha `.xlsx` com as mesmas colunas, linhas e totais, com valores numéricos

#### Scenario: Formato inválido
- **WHEN** o Administrador pede `formato=pdf`
- **THEN** a resposta é 400

### Requirement: Acesso restrito ao Administrador
O sistema SHALL permitir o relatório e a exportação somente ao Administrador; demais perfis recebem 403 e pedidos sem sessão, 401. Origem: RF-36, TDD §13.2.

#### Scenario: Recepção tenta consultar
- **WHEN** um usuário Recepção, Médico ou Paciente chama API-43 ou API-44
- **THEN** a resposta é 403

### Requirement: Tela de relatórios
A SPA SHALL oferecer ao Administrador `/app/relatorios`, com item de navegação, filtros de intervalo (padrão: mês corrente), agrupamento, médico e tipo de atendimento, tabela por período com linha de totais e valores em reais, e botão "Exportar" em CSV e Excel com os filtros aplicados. Outros perfis não veem o item e são levados a `/app/inicio`. Origem: RF-31 a RF-34, RNF-09, TDD §12.1.

#### Scenario: Consultar e exportar
- **WHEN** o Administrador escolhe o intervalo, agrupamento por mês e um médico e clica em "Exportar" CSV
- **THEN** a tabela mostra uma linha por mês e os totais em reais, e o download traz os mesmos dados

#### Scenario: Perfil sem acesso
- **WHEN** um usuário Recepção abre `/app/relatorios`
- **THEN** a navegação não mostra o item e a SPA o leva a `/app/inicio`
