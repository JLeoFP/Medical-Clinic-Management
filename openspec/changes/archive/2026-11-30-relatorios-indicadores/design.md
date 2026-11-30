# Design

## Context

A 3a (`cobranca-caixa`) entregou as tabelas `cobrancas` (com `medico_id`, `tipo_atendimento_id`, `paciente_id`, `valor_final`, `registrada_em`, `estornada`, `estornada_em`) e `fechamentos_caixa`, e o padrão "dia local como intervalo UTC" (`DiaLocal`, `RelogioClinica.ParaUtc`). `turnos` guarda `inicio` em `timestamptz`, `status` e o médico/tipo; `controles_futuros` guarda `status` e `data_prevista`. O TDD §8.7 já prevê relatórios agregados em SQL com `date_trunc` sobre o horário local e semana iniciando na segunda; §8.10 e DT-29 definem CSV (BOM, `;`, vírgula) e `.xlsx` com ClosedXML. A definição de faturamento (cobrado − estornos por data, como o caixa) é decisão do usuário em 2026-11-30 (ver proposal.md). Não há migration: tudo é leitura.

## Goals / Non-Goals

**Goals:**
- Uma única fonte de dados para tela e exportação (o arquivo é gerado do mesmo DTO de API-43).
- Agregação no banco, sem carregar cobranças/turnos linha a linha no processo.
- Mesma regra de dia local e de faturamento do fechamento de caixa, para os números baterem.

**Non-Goals:**
- Cache ou tabela materializada de relatórios (volume de uma clínica cabe numa consulta).
- Gráficos, agrupamento em colunas por médico/tipo, paginação do relatório (no máximo 367 linhas diárias).
- Auditoria de leitura dos relatórios (não há dado clínico; a auditoria do projeto cobre escritas).

## Decisions

### D1. Agregação em SQL com `date_trunc` no horário local
O repositório executa três consultas SQL parametrizadas (`Database.SqlQuery<T>` com `FormattableString`), cada uma filtrando a coluna de tempo pelo intervalo UTC `[ParaUtc(de 00:00), ParaUtc(ate+1 00:00))` (usa os índices existentes) e agrupando por `date_trunc(@unidade, coluna AT TIME ZONE 'America/Sao_Paulo')::date`:
1. cobranças por `registrada_em`: `sum(valor_final)`, `count(*)`;
2. cobranças por `estornada_em` (`estornada = true`): `sum(valor_final)`;
3. turnos `Atendido` por `inicio`: `count(*)`, `count(distinct paciente_id)`, com `GROUP BY ROLLUP` para o total de pacientes distintos do intervalo inteiro (não é somável a partir das linhas).
Filtros opcionais `medico_id`/`tipo_atendimento_id` entram como `(@medico IS NULL OR medico_id = @medico)`. `@unidade` vem de um mapeamento fixo `dia→day`, `semana→week`, `mes→month` (o `date_trunc('week')` do PostgreSQL começa na segunda), nunca do texto do usuário.
*Alternativas:* LINQ com `GroupBy` sobre conversão de fuso (tradução incerta no Npgsql e menos legível); carregar linhas e agrupar em C# (contraria TDD §8.7). Uma consulta única com `FULL JOIN` das três fontes foi descartada por legibilidade.

### D2. Montagem das linhas na Application
O handler de API-43 gera a sequência de períodos do intervalo (primeiro período = início do período que contém `de`; avança 1 dia, 7 dias ou 1 mês até passar `ate`), preenche cada um com os resultados esparsos das três consultas (ausente = 0) e calcula `faturamento = cobrado − estornos` e a linha de totais (somas; pacientes distintos vindos do ROLLUP). Essa função pura (`PeriodosRelatorio`) tem teste unitário, incluindo semana que começa antes de `de` e mês parcial.

### D3. Validação
`ObterFaturamentoQuery(DateOnly? De, DateOnly? Ate, string? Agrupamento, Guid? MedicoId, Guid? TipoAtendimentoId)` com FluentValidation: `de` e `ate` obrigatórios, `ate ≥ de` (erro em `ate`), `ate − de ≤ 366` dias, agrupamento ∈ {`dia`, `semana`, `mes`} (texto validado, como `meioPagamento`). A exportação usa a mesma query mais `formato` ∈ {`csv`, `xlsx`}. Médico/tipo inexistentes apenas resultam em zeros (não há 404).

### D4. Exportação na Infrastructure
Porta `IExportadorFaturamento` (Application) com `Csv(RelatorioFaturamentoDto)` e `Xlsx(RelatorioFaturamentoDto)` → `byte[]`; implementação `ExportadorFaturamento` em `Clinica.Infrastructure/Exportacao`, onde fica a dependência ClosedXML (DT-29). Colunas: Período, Cobrado, Estornos, Faturamento, Cobranças, Atendimentos, Pacientes atendidos; última linha "Total". CSV: UTF-8 com BOM, `;`, datas `dd/MM/yyyy`, decimais `0.00` com cultura pt-BR (vírgula, sem separador de milhar). XLSX: uma planilha "Faturamento", cabeçalho em negrito, valores numéricos com formato `#,##0.00` e datas como data. O endpoint devolve `Results.File(bytes, tipo, "faturamento-<de>-<ate>.<ext>")`.

### D5. Indicadores de controles
`IControles.IndicadoresAsync(DateOnly hoje)` faz uma única consulta EF agregada (`GroupBy(_ => 1)` com `Count` condicional) sobre `controles_futuros`: `NaJanela`, `Contatado`, `Agendado` e `vencidosSemTurno = status ∈ {NaJanela, Contatado} && data_prevista < hoje`, com `hoje` de `RelogioClinica.Hoje` (mesma regra de `vencido` da lista de trabalho). Query `IndicadoresControlesQuery` no arquivo `Controles.cs`, no padrão dos demais.

### D6. Contratos da API
- API-43 `GET /relatorios/faturamento?de=&ate=&agrupamento=&medicoId=&tipoAtendimentoId=` → `200 { de, ate, agrupamento, linhas: [ { periodo, cobrado, estornos, faturamento, quantidadeCobrancas, atendimentos, pacientesAtendidos } ], totais: { cobrado, estornos, faturamento, quantidadeCobrancas, atendimentos, pacientesAtendidos } }`.
- API-44 `GET /relatorios/faturamento/exportar?formato=csv|xlsx&…` → `200` com `text/csv; charset=utf-8` ou `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet` e `Content-Disposition: attachment`.
- API-22 `GET /controles/indicadores` → `200 { naJanela, contatados, agendados, vencidosSemTurno }`.
- `RelatoriosEndpoints.MapRelatorios` com a policy `Administrador`; API-22 entra em `ControlesEndpoints` com `AdministradorOuRecepcao`. Nenhum código de erro novo (400 de validação, 401, 403).

### D7. SPA
- `features/relatorios`: `RelatoriosApi` (`faturamento(filtros)` e `urlExportacao(filtros, formato)`) e página `/app/relatorios` com filtros (intervalo com padrão no mês corrente via `datas.ts`, agrupamento, médico e tipo carregados pelos métodos `medicos()`/`tipos()` já existentes em `TurnosApi`), `Tabela` com linha de totais e `formatarReais`. "Exportar CSV" e "Exportar Excel" são links `<a download>` para a URL de API-44 com os filtros atuais: GET com o cookie de sessão, sem XSRF nem manipulação de blob. Rota lazy com `administradorGuard` e item em `NAVEGACAO` só para Administrador.
- `features/inicio`: quando o usuário é Administrador, um bloco com quatro cartões alimentados por `ControlesApi.indicadores()` (API-22), vencidos com ícone Lucide + texto, link "Ver controles" para `/app/controles/todos`; erro exibido com `app-aviso`.

### D8. Testes
- Integração (`RelatoriosTests`, `IndicadoresControlesTests`): cenários da spec com dados criados pelos helpers das suítes de cobrança e controles e o relógio falso (registrar em um dia, estornar no seguinte, virada 23:30 local, filtros, coerência com o fechamento, matriz de perfis, 400 de validação); exportação abre o `.xlsx` com ClosedXML no teste e compara o CSV com o JSON de API-43 (cenário "Exportação" da HU-09).
- Unitário: `PeriodosRelatorio` (Application.Tests).
- Vitest: página de relatórios (filtros → chamada, totais, URL de exportação) e início do Administrador (cartões, erro).
- Sem E2E novo: o fluxo é leitura e está coberto pela integração + Vitest; o TDD §22.5 não prevê E2E para a 3b.

## Risks / Trade-offs

- [`AT TIME ZONE` na coluna impede índice no agrupamento] → o filtro de intervalo continua na coluna crua (usa índice); o `AT TIME ZONE` só atua nas linhas já filtradas.
- [Faturamento de dias passados muda quando há estorno posterior? Não: o estorno entra no dia do estorno] → coerente com o caixa; documentado no TDD §8.7.
- [Faturamento de um período pode ser negativo (só estornos)] → aceito, igual ao `total_geral` do caixa; a tela mostra o valor negativo em reais.
- [Download por link: um 400 abriria o JSON de erro no navegador] → os filtros já são validados no formulário antes de habilitar os links; risco residual baixo.
- [Nova dependência ClosedXML aumenta a imagem] → prevista em DT-29; fica só na Infrastructure.

## Migration Plan

Sem migration. Deploy normal da API e da SPA; rollback = versão anterior (nenhum dado é gravado). Ao fim da change, com a `main` atualizada e autorização do usuário, criar a tag `v1.2.0`.
