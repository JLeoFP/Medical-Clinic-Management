# Design

## Context

Motivação e escopo em `proposal.md`; comportamento em `specs/`. O que já existe e é reutilizado:

- `TipoAtendimento.TarifaVigente` e o CRUD de tarifas (API-37, RF-25) e o parâmetro `desconto_dinheiro_percentual` lido por `IParametros.ObterAsync` (CMP-08) existem desde a 1a.
- `Turno` (`Agendado → Cancelado | Atendido`) com `Versao` (`xmin`), `ITurnos`, handlers `CancelarTurnoHandler` (API-32) e `CancelarTurnoPortalHandler` (API-36).
- Pipeline MediatR com `ValidationBehavior` e `TransactionBehavior` (cada comando roda numa transação), `RelogioClinica` (`Hoje`, `ParaUtc`, `ParaLocal`, fuso America/Sao_Paulo), `IUsuarioAtual`, `AuditoriaInterceptor` para entidades `IAuditavel`, tradução de violação de índice único para 409 já usada em `turno.horario_ocupado`.
- Policy `AdministradorOuRecepcao` em `ConfiguracaoApi.Policies`; `NAVEGACAO` e `perfilGuard`/`algumPerfilGuard` na SPA; `/dev/relogio` para deslocar o relógio no E2E.

O modelo de dados segue o TDD §9.2 (`cobrancas`, `fechamentos_caixa`) e as regras de §8.6/§8.7, já atualizadas nesta branch.

## Goals / Non-Goals

**Goals:**
- Cálculo puro e testável sem banco; valores em `decimal`/`numeric(10,2)` e `numeric(12,2)` nos totais.
- Nenhuma cobrança fica fora do fechamento da sua data, mesmo com operações concorrentes.
- Nenhum turno termina cancelado com cobrança ativa, mesmo com operações concorrentes.

**Non-Goals:**
- Agregações por semana/mês, filtros e exportação (3b); reabertura de caixa; edição de cobrança (só estorno).
- `podeAlterar` de API-33 continua dependendo só da antecedência; o turno pago responde 422 ao tentar cancelar.

## Decisions

### D1. Domínio em `Clinica.Domain/Cobrancas` (plural, como `Pacientes`, para o namespace não colidir com a classe `Cobranca`)
- `MeioPagamento { Credito, Debito, Dinheiro }`, persistido como texto (CHECK da tabela).
- `CalculadoraCobranca.Calcular(decimal tarifa, MeioPagamento meio, decimal percentual)` → `(bruto, percentual, desconto, final)`, estática e pura; desconto com `Math.Round(bruto * pct / 100, 2, MidpointRounding.AwayFromZero)` só para `Dinheiro` (para os demais o percentual gravado é 0).
- `Cobranca : AggregateRoot, IAuditavel`, criada a partir do `Turno` (copia paciente, médico e tipo) e do resultado da calculadora; recusa turno `Cancelado` (`cobranca.turno_cancelado`); `Estornar(justificativa, usuario, agora)` recusa a já estornada (`cobranca.ja_estornada`). Sem método de exclusão.
- `FechamentoCaixa : AggregateRoot, IAuditavel` construído com a data e os totais já agregados; imutável.
- *Alternativa descartada:* calcular no handler. A calculadora isolada é o que o TDD pede para teste unitário (§17, HU-08) e é reutilizada pela prévia e pelo registro.

### D2. Snapshot no registro
A cobrança grava `valor_bruto` e `percentual_desconto` lidos no instante do registro (tarifa do tipo do turno e parâmetro). Nada é recalculado depois; HU-10 sai de graça. A prévia (API-38) usa o mesmo caminho sem gravar.

### D3. Serialização por data com advisory lock
Registro (API-39), estorno (API-40) e fechamento (API-41) chamam primeiro `ICaixa.BloquearDataAsync(data)`, que executa `SELECT pg_advisory_xact_lock(<chave>)` com chave derivada da data (`data.DayNumber` somado a uma constante do domínio "caixa"). O lock vale até o commit da transação do comando. Depois do lock:
- registro/estorno: se existe fechamento para `relogio.Hoje` → 422 `caixa.fechado`;
- fechamento: se já existe → 409 `caixa.ja_fechado`; senão agrega, grava e vincula as cobranças.

O índice `UNIQUE (data)` continua como rede de segurança e é traduzido para 409 `caixa.ja_fechado`.
*Alternativas descartadas:* isolamento `SERIALIZABLE` (exige repetir transações e mexer no `TransactionBehavior` global); aceitar a corrida (cobrança gravada fora do fechamento, o que a spec proíbe).

### D4. Turno pago não é cancelado: lock da linha do turno
`ITurnos.BloquearAsync(id)` executa `SELECT ... FROM clinica.turnos WHERE id = @id FOR UPDATE` e é chamado no registro da cobrança e nos dois cancelamentos antes de ler o turno. Com isso:
- o registro relê o status depois de um cancelamento concorrente e recusa `cobranca.turno_cancelado`;
- o cancelamento verifica `ICobrancas.ExisteAtivaAsync(turnoId)` depois de um registro concorrente e recusa `turno.possui_cobranca`.

No portal, a ordem das verificações é: turno do paciente (404) → situação (`turno.status_invalido`) → antecedência → cobrança ativa. A mensagem de `turno.possui_cobranca` orienta contatar a clínica nos dois canais.
*Alternativa descartada:* reaproveitar o `xmin` do turno; o registro da cobrança não altera o turno, então o token não detecta o conflito.

### D5. Unicidade da cobrança ativa
`ux_cobrancas_turno_ativa UNIQUE (turno_id) WHERE estornada = false`. O handler verifica antes (mensagem amigável) e a violação do índice é traduzida para 409 `cobranca.turno_ja_cobrado` pelo mesmo tradutor de `turno.horario_ocupado` (mapa índice → `code` em `ConfiguracaoApi`), que também ganha `fechamentos_caixa` → `caixa.ja_fechado`. Com o lock de D4 a verificação prévia já resolve a corrida; o índice cobre qualquer outro caminho.

### D6. Dia local como intervalo UTC
Para a data `d`: `[RelogioClinica.ParaUtc(d 00:00), RelogioClinica.ParaUtc(d+1 00:00))`. As consultas de API-50 e do fechamento filtram `registrada_em` (e `estornada_em` para os estornos) por esse intervalo, aproveitando o índice `(registrada_em)`. *Alternativa descartada:* `AT TIME ZONE` na coluna, que impede o uso do índice; fica para os relatórios agregados da 3b.

### D7. Agregação do fechamento
As cobranças registradas no intervalo são carregadas rastreadas e somadas no domínio (`TotaisCaixa.De`, por meio, descontos e contagem); uma consulta soma o `valor_final` das estornadas no intervalo; `total_geral = dinheiro + crédito + débito − estornos` (pode ser negativo num dia só de estornos). O vínculo é `Cobranca.VincularAo(fechamento)` nas entidades rastreadas: o EF grava o fechamento antes das atualizações que o referenciam e a auditoria registra cada vínculo. Volume diário é pequeno (dezenas de linhas). *Alternativa descartada na implementação:* `ExecuteUpdateAsync`, que roda antes do `SaveChanges` e violaria a FK para o fechamento ainda não inserido.

### D8. Contratos da API
- API-38 `GET /cobrancas/previa?turnoId=&meioPagamento=` → `200 { valorBruto, percentualDesconto, desconto, valorFinal }`.
- API-39 `POST /cobrancas { turnoId, meioPagamento }` → `201 { id, valorBruto, percentualDesconto, desconto, valorFinal, registradaEm }` (TDD §10.3).
- API-50 `GET /cobrancas?data=` (registradas na data, usada pelo caixa) ou `?turnosDaData=` (cobranças dos turnos da data, usada pela tela de cobranças; exatamente um dos dois) → `200 [ { id, turnoId, pacienteNome, medicoNome, tipoAtendimentoNome, meioPagamento, valorBruto, desconto, valorFinal, registradaEm, funcionarioNome, estornada, estornadaEm, estornadaPorNome, justificativaEstorno } ]`; o filtro por turno usa o início do turno.
- API-40 `POST /cobrancas/{id}/estornar { justificativa }` → `200 { id, estornada, estornadaEm, justificativaEstorno }`; a SPA recarrega API-50 para ver os nomes. `meioPagamento` chega como texto e é validado (400 no campo), como `canal` nos controles.
- API-41 `POST /caixa/fechamentos { data }` → `201 { data, totalDinheiro, totalCredito, totalDebito, totalDescontos, totalEstornos, totalGeral, quantidadeCobrancas, funcionarioNome, fechadoEm }`; API-42 `GET /caixa/fechamentos/{data}` → `200` no mesmo formato ou 404 `http.404`.
- Horários devolvidos no fuso da clínica (`RelogioClinica.ParaLocal`), como nos turnos. Todos com `AdministradorOuRecepcao`.
- Códigos novos: `cobranca.turno_ja_cobrado` (409), `cobranca.turno_cancelado` (422), `cobranca.ja_estornada` (422), `caixa.fechado` (422), `caixa.ja_fechado` (409), `caixa.data_futura` (422), `turno.possui_cobranca` (422).

### D9. Organização do backend
`Clinica.Application/Cobrancas/Cobrancas.cs` (comandos, queries, DTOs, `ICobrancas`) e `Caixa.cs` (`ICaixa`), no padrão de `Agenda/Turnos.cs`; repositórios em `Clinica.Infrastructure/Cadastros` como os demais; configurações EF e migration `Cobrancas`. Endpoints de cobranças e caixa num único `CobrancasEndpoints.MapCobrancas`, registrado como `MapTurnos`. A migration também revoga `DELETE`/`TRUNCATE` de `cobrancas` e `fechamentos_caixa` para o papel `clinica_app` (RN-11).

### D10. SPA
- `features/cobrancas`: `CobrancasApi` (previa, registrar, doDia, estornar) e página `/app/cobrancas` que cruza os turnos da data (API-29) com as cobranças dos turnos da data (API-50 com `turnosDaData`) por `turnoId`, de modo que um pagamento antecipado aparece como "Cobrado, pago em dd/mm/aaaa" no dia do turno e continua no caixa do dia em que foi registrado; diálogo de cobrança (meio → prévia → confirmar) e diálogo de estorno (justificativa obrigatória) com `DialogoService`; valores com `formatarReais` (`Intl.NumberFormat` pt-BR/BRL em `shared/pipes/formatos.ts`), que funciona também nas linhas montadas em TypeScript.
- Página `/app/caixa` em `features/cobrancas`, com o mesmo `CobrancasApi` (fechar, obter; 404 vira `null`): tenta API-42; com 404 mostra API-50 da data e o botão "Fechar caixa" (só para hoje ou datas anteriores) com confirmação.
- Rotas lazy com `algumPerfilGuard('Administrador', 'Recepcao')` e dois itens em `NAVEGACAO`.

### D11. E2E fluxo 3
`cobranca-caixa.spec.ts` desloca o relógio com `/dev/relogio` para uma data sem fechamento (derivada do instante da execução, dias à frente), prepara médico com agenda e turno via API como os demais specs, cobra em dinheiro pela tela, confere R$ 180,00, fecha o caixa e confere os totais; no fim devolve o relógio ao instante real (como `controles.spec.ts`). Assim reexecuções locais não esbarram em `caixa.ja_fechado`.

## Risks / Trade-offs

- [Advisory lock serializa todas as cobranças do dia] → O volume é de dezenas por dia numa clínica; a espera é de milissegundos. Aceito.
- [Chave do advisory lock colidir com outro uso] → Não há outro uso de advisory lock no projeto; a chave usa uma constante própria do caixa e fica documentada no repositório.
- [Fuso e virada de dia] → Intervalo calculado só por `RelogioClinica`; teste de integração com cobrança às 23:30 locais (02:30 UTC do dia seguinte).
- [Total geral negativo num dia só de estornos] → É o reflexo correto do caixa; a tela mostra o sinal sem tratamento especial.
- [E2E dependente do relógio deslocado] → Relógio sempre devolvido no `afterAll`; data alvo única por execução.
- [Fechamento esquecido num dia] → Pode ser gerado depois para a data anterior; registros e estornos nesse dia passado não são bloqueados, pois o bloqueio só olha o caixa de hoje.

## Migration Plan

Migration aditiva `Cobrancas` (duas tabelas, índices e CHECKs), aplicada pelo fluxo atual de migrations. Rollback: reverter para a migration anterior remove as tabelas; como não há dados de produção antes da Fase 5, não há conversão de dados.
