# Tasks

> Origem: TDD-001 §22.5, incremento 3b (Fase 3, PRD v1.2). Branch: `feat/relatorios-indicadores`. Fecha a Fase 3; a tag `v1.2.0` só é criada depois do merge e com autorização do usuário.

## 1. Documento de origem

- [x] 1.1 Atualizar o TDD §8.7 com a definição de faturamento do relatório (cobrado por `registrada_em` − estornos por `estornada_em`, mesma regra do caixa; decisão do usuário em 2026-11-30), atendimentos/pacientes por `inicio` dos turnos *Atendidos* e o limite de 366 dias; conferir que nada contradiz o PRD (RF-31 a RF-35) e commitar como `docs(tdd)`

## 2. Indicadores de controles (API-22)

- [x] 2.1 Implementar `IControles.IndicadoresAsync(hoje)` com uma consulta agregada (D5), `IndicadoresControlesQuery` em `Controles.cs` e `GET /controles/indicadores` em `ControlesEndpoints` (`AdministradorOuRecepcao`); testes de integração `IndicadoresControlesTests`: cenário de contagens (3/2/4/2 com Pendente e Cancelado fora), data prevista igual a hoje não vencida, sem controles → zeros, Médico/Paciente → 403, sem sessão → 401, rota não conflita com `/controles/{id}`

## 3. Relatório de faturamento (API-43)

- [x] 3.1 Criar `Clinica.Application/Relatorios/Relatorios.cs` com DTOs de D6, porta `IRelatorios` e a função pura `PeriodosRelatorio` (sequência de períodos dia/semana/mês, preenchimento com zeros, faturamento e totais — D2); testes unitários em Application.Tests: semana iniciada antes de `de`, mês parcial, intervalo de um dia, período sem movimento, faturamento negativo
- [x] 3.2 Implementar `ObterFaturamentoQuery` com validador (D3: obrigatórios, `ate ≥ de` com erro em `ate`, ≤ 366 dias, agrupamento válido) e o repositório `RelatoriosRepositorio` em `Clinica.Infrastructure/Cadastros` com as três consultas SQL de D1 (unidade por mapeamento fixo, filtros opcionais, ROLLUP de pacientes); registrar na DI
- [x] 3.3 Criar `RelatoriosEndpoints.MapRelatorios` (policy `Administrador`) com API-43 e registrá-lo como os demais; testes de integração `RelatoriosTests`: agrupamento diário/semanal/mensal, faturamento do dia (380,00), estorno em outro dia, coerência com o fechamento de caixa, paciente com dois atendimentos (3 atendimentos / 2 pacientes), turno agendado/cancelado fora, virada 23:30 local, filtro por médico e combinado, 400 (invertido, > 366 dias, agrupamento inválido), Recepção/Médico/Paciente → 403

## 4. Exportação (API-44)

- [x] 4.1 Adicionar `ClosedXML` ao `Directory.Packages.props` e à Infrastructure; criar a porta `IExportadorFaturamento` e `ExportadorFaturamento` em `Clinica.Infrastructure/Exportacao` (D4: BOM, `;`, pt-BR, linha "Total"; planilha "Faturamento" com números e datas); verificar com `dotnet build` sem avisos novos
- [ ] 4.2 Implementar `ExportarFaturamentoQuery` (mesma validação + `formato` csv|xlsx) e `GET /relatorios/faturamento/exportar` devolvendo `Results.File` com nome `faturamento-<de>-<ate>.<ext>`; testes de integração: cenário "Exportação" da HU-09 (CSV mensal filtrado por médico igual ao JSON de API-43, com BOM e `;`), `.xlsx` aberto com ClosedXML com as mesmas linhas e valores numéricos, `formato=pdf` → 400, Recepção → 403

## 5. Frontend

- [ ] 5.1 Criar `features/relatorios/relatorios.api.ts` (`faturamento`, `urlExportacao`) e adicionar `indicadores()` a `ControlesApi`; testes Vitest com `HttpTestingController` (parâmetros enviados e URL de exportação com os filtros)
- [ ] 5.2 Criar a página `/app/relatorios` (D7): filtros com padrão no mês corrente, agrupamento, médico e tipo via `TurnosApi`, `Tabela` com linha de totais em `formatarReais`, links "Exportar CSV"/"Exportar Excel" desabilitados com filtros inválidos; rota lazy com `administradorGuard` e item "Relatórios" em `NAVEGACAO` só para Administrador; testes Vitest: consulta e totais, estado vazio, erro, links de exportação, Recepção sem item e redirecionada a `/app/inicio`
- [ ] 5.3 Mostrar os indicadores no `/app/inicio` do Administrador (quatro cartões, vencidos com ícone Lucide + texto, link para `/app/controles/todos`, erro com `app-aviso`); Recepção e Médico inalterados; testes Vitest: cartões com contagens, erro sem números, Recepção continua com a lista de trabalho; verificar foco, rótulos e contraste (revisão de UI com o subagente `design-reviewer`)

## 6. Documentação e verificação final

- [ ] 6.1 Atualizar o TDD: contratos de API-22, API-43 e API-44 em §10.3, nota do incremento 3b em §22.5 e matriz §21 (RF-31 a RF-35 e o cenário "Exportação" da HU-09 → testes reais)
- [ ] 6.2 Rodar `dotnet test` (backend completo, cobertura Domain/Application sem queda), `npm test` e o build de produção do frontend, e a suíte E2E existente sem regressões; registrar os números no PR

## Workflow follow-up

- Abrir o PR para `main` com `.github/pull_request_template.md` e labels existentes adequadas.
- Após o merge, sincronizar as specs e arquivar a change (`openspec-sync-specs` / `openspec-archive-change`).
- Com autorização do usuário, criar a tag `v1.2.0` na `main`.
