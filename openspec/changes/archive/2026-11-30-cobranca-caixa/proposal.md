## Why

Hoje a recepção calcula o valor de cada atendimento e o desconto de dinheiro à mão e fecha o caixa em planilhas, o que gera erros de cobrança e um fechamento trabalhoso (PRD §2, OBJ-04). Este é o incremento **3a** da Fase 3 (TDD §22.5, PRD v1.2, tag `v1.2.0` ao fim da 3b): entrega a cobrança automática por turno com o desconto configurável, o estorno sem apagar registros e o fechamento de caixa diário (RF-25 a RF-30, HU-08, HU-10 e o cenário "Fechamento de caixa diário" da HU-09). Relatórios, exportação e indicadores ficam para a 3b (`relatorios-indicadores`).

## What Changes

- **Prévia (API-38):** `GET /cobrancas/previa?turnoId=&meioPagamento=` calcula valor bruto (tarifa vigente do tipo do turno), desconto (percentual do parâmetro `desconto_dinheiro_percentual`, só para `Dinheiro`, arredondado a 2 casas) e valor final, sem gravar.
- **Registro (API-39):** `POST /cobrancas` grava a cobrança com snapshot da tarifa e do percentual, paciente, médico, tipo, meio de pagamento, data/hora e funcionário (RF-28). Uma cobrança ativa por turno (409 `cobranca.turno_ja_cobrado`); turno cancelado não é cobrado (422 `cobranca.turno_cancelado`). O caso habitual é cobrar o turno `Agendado` na recepção, antes da consulta; turnos `Atendido` também podem ser cobrados (PRD §9.3, clarificação do usuário em 2026-11-30). Alterar a tarifa depois não muda cobranças já registradas (HU-10).
- **Consulta do dia (API-50, nova):** `GET /cobrancas?data=` lista as cobranças registradas na data local, inclusive estornadas, para a tela de cobranças e para conferir antes de fechar o caixa.
- **Estorno (API-40):** `POST /cobrancas/{id}/estornar` com justificativa obrigatória; o registro nunca é apagado (RN-11) e o turno pode voltar a ser cobrado. Estornar uma cobrança de dia já fechado é aceito e entra no caixa do dia do estorno.
- **Fechamento de caixa (API-41, API-42):** `POST /caixa/fechamentos` gera o fechamento de uma data local (hoje ou anterior, um por data, 409 `caixa.ja_fechado`) com totais por meio de pagamento, descontos, estornos, total geral e quantidade; `GET /caixa/fechamentos/{data}` o consulta (404 se não houver). Com o caixa de hoje fechado, registrar ou estornar responde 422 `caixa.fechado` (decisão do usuário em 2026-11-30).
- **Turno pago não é cancelado:** API-32 (Recepção) e API-36 (portal) passam a recusar com 422 `turno.possui_cobranca` o cancelamento de um turno com cobrança ativa; é preciso estornar antes (decisão do usuário em 2026-11-30).
- **SPA:** `/app/cobrancas` (turnos do dia com situação da cobrança, cobrar com prévia e confirmação, estornar com justificativa) e `/app/caixa` (conferência do dia, fechar com confirmação, consultar fechamentos anteriores); itens de navegação para Administrador e Recepção.
- **Testes:** cenários Gherkin de HU-08 (200 → 180 em dinheiro; débito sem desconto), HU-10 ("Alterar tarifa") e "Fechamento de caixa diário" da HU-09 em integração; `CalculadoraCobranca` em unitário; **E2E fluxo 3** (recepção cobra em dinheiro e fecha o caixa).

Fora desta change: relatórios, exportação CSV/XLSX, indicadores de controles e tela inicial do Administrador (3b); reabertura de caixa; pagamento online e processamento de cartão (RN-06); convênios (RF-39). A tabela de tarifas (RF-25) e o parâmetro de desconto (RF-27) já existem desde a 1a e só ganham o uso aqui.

## Capabilities

### New Capabilities
- `cobrancas`: cálculo, prévia, registro, consulta do dia e estorno de cobranças por turno, com snapshot de tarifa e desconto, imutabilidade financeira e a tela de cobranças.
- `fechamento-caixa`: fechamento de caixa diário por data local, com totais por meio de pagamento, descontos e estornos, bloqueio de operações no dia fechado e a tela de caixa.

### Modified Capabilities
- `turnos-agenda`: o cancelamento pela Recepção (API-32) passa a recusar turnos com cobrança ativa.
- `portal-turnos`: o cancelamento pelo portal (API-36) passa a recusar turnos com cobrança ativa.

## Impact

- Backend: domínio `Clinica.Domain/Cobranca` (`Cobranca`, `MeioPagamento`, `CalculadoraCobranca`, `FechamentoCaixa`); comandos/queries em `Clinica.Application/Cobranca`; `CobrancasEndpoints` e `CaixaEndpoints` com a policy `AdministradorOuRecepcao` existente; checagem de cobrança ativa nos handlers de cancelamento (API-32, API-36). Migration com `cobrancas` e `fechamentos_caixa` (TDD §9.2).
- Frontend: `features/cobrancas` (telas de cobranças e de caixa), itens em `NAVEGACAO`; reuso de `Tabela`, `DialogoService`, `datas.ts` e do tipo `Turno` da agenda, mais `formatarReais` em `shared/pipes`; E2E `cobranca-caixa.spec.ts` usando `/dev/relogio`.
- Dependências novas: nenhuma (ClosedXML entra só na 3b).
- Rastreabilidade: RF-25 a RF-30, RN-04, RN-05, RN-06, RN-10, RN-11, HU-08, HU-09 (fechamento), HU-10 (tarifa); CMP-06, CMP-07, CMP-08; API-32, API-36, API-38 a API-42, API-50 (nova); DT-14, DT-15, DT-26; TDD §8.6, §8.7, §9.2, §22.5.
- Documentos: o TDD já registra a divisão 3a/3b, API-50 e as regras novas (commit `docs(tdd)` desta branch); ao fim, recebe os novos códigos de erro em §10.4, os contratos de API-40 a API-42 e API-50 e a matriz §21 com os testes reais.
