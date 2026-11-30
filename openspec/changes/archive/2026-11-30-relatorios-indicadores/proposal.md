## Why

A administradora ainda monta em planilhas o faturamento e os atendimentos por dia, semana e mês, e não tem uma visão rápida de quantos controles futuros estão parados ou vencidos (PRD §2, OBJ-04, Entrevista §1, §3, §5). Com a cobrança e o caixa entregues na 3a (`cobranca-caixa`), os dados já existem; este é o incremento **3b** da Fase 3 (TDD §22.5, PRD v1.2), que fecha a fase e libera a tag `v1.2.0` (RF-31 a RF-35, cenário "Exportação" da HU-09).

## What Changes

- **Relatório de faturamento e atendimentos (API-43):** `GET /relatorios/faturamento?de=&ate=&agrupamento=dia|semana|mes&medicoId=&tipoAtendimentoId=`, só Administrador. Uma linha por período (semana iniciando na segunda-feira, mês pelo primeiro dia), inclusive períodos sem movimento, e uma linha de totais. Por período: total cobrado (cobranças registradas), total de estornos (cobranças estornadas no período), **faturamento = cobrado − estornos** (mesma regra do fechamento de caixa, decisão do usuário em 2026-11-30), quantidade de cobranças, atendimentos (turnos *Atendidos*) e pacientes atendidos (distintos no período). Datas no fuso da clínica (DT-26). Filtros opcionais por médico e tipo de atendimento valem para cobranças e turnos (RF-33). Período inválido ou maior que 366 dias → 400.
- **Exportação (API-44):** `GET /relatorios/faturamento/exportar?formato=csv|xlsx&…` com os mesmos parâmetros e exatamente os mesmos dados da tela: CSV UTF-8 com BOM, separador `;` e decimais com vírgula, ou planilha `.xlsx` (DT-29, CMP-10).
- **Indicadores de controles (API-22):** `GET /controles/indicadores` para Administrador e Recepção, com as contagens de controles *Na janela*, *Contatados*, *Agendados* e vencidos sem turno (`NaJanela`/`Contatado` com data prevista anterior a hoje, mesma regra da lista de trabalho) (RF-35).
- **SPA:** `/app/relatorios` (filtros de período, agrupamento, médico e tipo; tabela com linha de totais em reais; botão "Exportar" CSV/Excel), só Administrador, com item de navegação; `/app/inicio` do Administrador passa a mostrar os quatro indicadores com link para os controles.
- **Testes:** integração da agregação diária, semanal e mensal, virada do dia no fuso, estornos, filtros, indicadores e matriz de perfis; unitário do CSV/XLSX; cenário "Exportação" da HU-09; Vitest da tela de relatórios e do início do Administrador.

Fora desta change: gráficos (decisão do usuário: só tabela com totais); agrupamento em colunas por médico ou tipo (RF-33 é atendido com os filtros, como define API-43 no TDD); exportação de outras telas; avisos automáticos (RF-38, v2).

## Capabilities

### New Capabilities
- `relatorios-faturamento`: relatório de faturamento e atendimentos por dia, semana e mês com filtros, exportação CSV/XLSX e a tela `/app/relatorios`.
- `indicadores-controles`: contagens de controles por situação e vencidos sem turno (API-22) e sua exibição no início do Administrador.

### Modified Capabilities
<!-- Nenhuma: o início da Recepção (lista-trabalho-contatos) e a regra de vencido (controles-futuros) não mudam. -->

## Impact

- Backend: `Clinica.Application/Relatorios` (query, DTO, porta de leitura e geradores CSV/XLSX); query de indicadores em `Clinica.Application/Controles`; leitura agregada em SQL na Infrastructure; `RelatoriosEndpoints` (policy `Administrador`) e rota nova em `ControlesEndpoints` (policy `AdministradorOuRecepcao`). Sem migration: lê `cobrancas`, `turnos` e `controles_futuros` existentes.
- Frontend: `features/relatorios` (tela e API), rota com `administradorGuard`, item em `NAVEGACAO`; bloco de indicadores em `features/inicio`; reuso de `formatarReais`, `datas.ts` e das listas de médicos e tipos já usadas na agenda.
- Dependências novas: `ClosedXML` no backend (DT-29, já prevista no TDD).
- Rastreabilidade: RF-31 a RF-35, HU-09 (exportação), OBJ-04; CMP-05, CMP-07, CMP-10; API-22, API-43, API-44; DT-26, DT-29; TDD §8.7, §8.10, §12.1, §22.5.
- Documentos: o TDD §8.7 passa a registrar a definição de faturamento do relatório (cobrado − estornos por data) antes da implementação; ao fim, recebe os contratos de API-22, API-43 e API-44 e a matriz §21 com os testes reais.
