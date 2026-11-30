# Tasks

> Origem: TDD-001 §22.5, incremento 3a (Fase 3, PRD v1.2). Branch: `feat/cobranca-caixa`. A tag `v1.2.0` só é criada ao fim da 3b (`relatorios-indicadores`).

## 1. Domínio

- [x] 1.1 Criar `MeioPagamento` e `CalculadoraCobranca` em `Clinica.Domain/Cobrancas` (D1); testes unitários: 200 → 20/180 em dinheiro, débito e crédito sem desconto, percentual 15 sobre 150 (22,50/127,50), arredondamento de 99,95 (10,00/89,95), percentual 0 e tarifa 0
- [x] 1.2 Criar a entidade `Cobranca` (snapshot de turno, tarifa e percentual; recusa turno `Cancelado` com `cobranca.turno_cancelado`; `Estornar` com justificativa, instante e usuário; `cobranca.ja_estornada`) e `FechamentoCaixa` imutável; testes unitários de cada regra

## 2. Persistência

- [x] 2.1 Configurar `cobrancas` e `fechamentos_caixa` no `ClinicaDbContext` conforme TDD §9.2 (CHECKs de meio, `valor_final = valor_bruto − desconto`, justificativa obrigatória se estornada; `ux_cobrancas_turno_ativa`, `UNIQUE (data)` e índices de `registrada_em`, FKs `restrict`) e gerar a migration `Cobrancas`; teste de persistência que aplica a migration e prova os CHECKs e o índice parcial
- [x] 2.2 Implementar `ICobrancas` (adicionar, obter, `ExisteAtivaAsync`, listar do dia com nomes), `ICaixa` (`BloquearDataAsync` com `pg_advisory_xact_lock`, obter por data, adicionar; agregação e vínculo no domínio conforme D7) e `ITurnos.BloquearAsync` (`FOR UPDATE`); mapear `ux_cobrancas_turno_ativa` → `cobranca.turno_ja_cobrado` e o índice de `fechamentos_caixa` → `caixa.ja_fechado` em `ConfiguracaoApi`; testes de integração do repositório (intervalo do dia local com 23:30 de São Paulo)

## 3. Cobranças na API (API-38, API-39, API-40, API-50)

- [x] 3.1 Implementar API-38 (prévia) e API-39 (registro) com lock da data e do turno, checagem de `caixa.fechado`, cobrança ativa e funcionário da sessão; testes de integração dos cenários Gherkin de HU-08 (dinheiro e débito), pagamento antes da consulta (turno `Agendado` cobrado e depois `Atendido` pela evolução, cobrança intacta) e depois do atendimento, turno inexistente (404), turno cancelado (422), turno já cobrado (409), concorrência (1×201 e 1×409), prévia sem gravação, Médico/Paciente → 403 e auditoria do registro
- [x] 3.2 Escrever o teste de integração de HU-10 ("Alterar tarifa": 150 → 170 mantém a cobrança registrada) e do percentual alterado depois do registro, verificando que nenhum código novo é necessário além do snapshot
- [x] 3.3 Implementar API-50 (cobranças do dia, inclusive estornadas, ordenadas por registro) e API-40 (estorno com validação de justificativa ≤ 500); testes de integração: lista com ativa e estornada, dia vazio, sem justificativa (400), já estornada (422), turno volta a ser cobrável, estorno de cobrança de dia anterior aceito

## 4. Fechamento de caixa na API (API-41, API-42)

- [x] 4.1 Implementar API-41 (lock da data, data futura → 422, 409 se já fechado, agregação por meio, descontos, estornos do dia, total geral e vínculo) e API-42 (404 sem fechamento); testes de integração: cenário Gherkin "Fechamento de caixa diário" (180 + 200 + 150 = 530, descontos 20), dia sem cobranças, estorno no mesmo dia, estorno de dia anterior, virada do dia no fuso, fechamento repetido e concorrente (1×201 e 1×409), Médico/Paciente → 403
- [x] 4.2 Recusar registro e estorno com o caixa de hoje fechado (`caixa.fechado`); testes de integração dos dois casos e da corrida cobrança × fechamento (a cobrança entra no fechamento ou é recusada; nunca fica sem vínculo)

## 5. Turno pago não é cancelado (API-32, API-36)

- [x] 5.1 Nos handlers de API-32 e API-36, bloquear o turno (`ITurnos.BloquearAsync`) e recusar com 422 `turno.possui_cobranca` quando houver cobrança ativa, mantendo a ordem do portal (404 → situação → antecedência → cobrança); testes de integração: Recepção e portal com cobrança ativa, cobrança estornada permite cancelar, e os testes existentes de API-32/API-36 verdes sem alteração

## 6. Frontend

- [x] 6.1 Criar `CobrancasApi` (cobranças e caixa num só serviço) com os contratos de D8; testes Vitest com `HttpTestingController`
- [x] 6.2 Criar `/app/cobrancas`: data (padrão hoje), turnos da data cruzados com API-50, ação "Cobrar" só para turno não cancelado e sem cobrança ativa, diálogo meio → prévia → confirmar, diálogo de estorno com justificativa obrigatória, mensagens de `caixa.fechado`, `cobranca.turno_ja_cobrado` e `cobranca.turno_cancelado`; testes Vitest dos cenários da tela de cobranças
- [x] 6.3 Criar `/app/caixa`: fechamento existente ou conferência das cobranças do dia com "Fechar caixa" e confirmação, consulta de datas anteriores, totais em reais; testes Vitest dos cenários da tela de caixa (incluindo 404 → conferência e 409 ao fechar)
- [x] 6.4 Registrar as rotas lazy com `algumPerfilGuard('Administrador', 'Recepcao')` e os itens "Cobranças" e "Caixa" em `NAVEGACAO`; exibir a mensagem de `turno.possui_cobranca` na agenda e no portal; testes Vitest da navegação por perfil e verificação de foco, rótulos e anúncios acessíveis

## 7. E2E, documentação e verificação

- [x] 7.1 Escrever o E2E Playwright `cobranca-caixa.spec.ts` (**fluxo 3**, D11): relógio deslocado para data sem fechamento, turno preparado via API, cobrança em dinheiro pela tela (R$ 180,00), fechamento do caixa e conferência dos totais; relógio devolvido no fim
- [x] 7.2 Atualizar o TDD: códigos novos em §10.4, contratos de API-40 a API-42 e API-50 em §10.3, nota do incremento 3a em §22.5 e matriz §21 (RF-25 a RF-30, HU-08, HU-10 e o fechamento da HU-09 → testes reais); conferir que nada contradiz o PRD
- [ ] 7.3 Executar build, lint e todos os testes (backend com gate de cobertura, Vitest e E2E com `docker compose up -d --build api web`) verdes localmente; conferir os cenários Gherkin de HU-08, HU-10 e "Fechamento de caixa diário"

## Workflow follow-up

- Atualizar a branch com a `main` e abrir o PR com `.github/pull_request_template.md` a partir de `feat/cobranca-caixa`, aplicando as labels existentes que sustentem o conteúdo (consultar antes).
- Sincronizar/arquivar a change (`openspec-sync-specs` / `openspec-archive-change`) após o merge.
- Seguir para a 3b (`relatorios-indicadores`); a tag `v1.2.0` só quando a 3b estiver na `main` e o usuário autorizar.
