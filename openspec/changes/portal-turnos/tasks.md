# Tasks

> Origem: TDD-001 §22.4, incremento 2b (Fase 2, PRD v1.1). Branch: `feat/portal-turnos`. Pré-requisito: 2a (`portal-conta-acesso`) já na `main`. Ao concluir, a Fase 2 fecha com a tag `v1.1.0`.

## 1. Domínio e aplicação (regras compartilhadas)

- [ ] 1.1 Adicionar `Turno.ExigirAntecedencia(agora, horas)` (limite inclusivo `≥`, erro `turno.antecedencia_insuficiente` com orientação de contatar a clínica); testes unitários no limite exato, 1 minuto antes e com antecedência 0
- [ ] 1.2a Antes de refatorar, escrever testes de caracterização de API-30/API-31 que fixem o comportamento atual: médico inativo com horário ocupado → `turno.medico_inativo`; reprogramar para o horário que o turno já ocupa não dá 409 (`excetoId`); marcação com controle `NaJanela` do mesmo médico → controle `Agendado`; rodá-los verdes contra o código atual
- [ ] 1.2 Extrair só a validação do novo horário (slot/janela/passado e ocupação com `excetoId`) para `ValidarNovoHorarioAsync(medico, inicio, excetoId)` e usá-la nos handlers de API-30/API-31, sem mover carga de entidades, checagem de ativos, `InformarVersao` nem transação; a `OrigemTurno` passa a ser informada na criação do turno; testes de 1.2a e os existentes de API-28 a API-32 verdes sem alteração
- [ ] 1.3 Adicionar `IPacientes.ObterPorUsuarioAsync` e `ITurnos.ListarPorPacienteAsync` (com nomes de médico e tipo) na infraestrutura; testes de repositório/integração

## 2. API do portal (API-33 a API-36 e API-49)

- [ ] 2.1 Implementar API-33 (`GET /portal/turnos`, policy `Paciente`, paciente da sessão, `podeAlterar` pela antecedência) e API-49 (`GET /portal/tipos-atendimento`, só id e nome dos ativos); testes de integração: isolamento entre pacientes, turno marcado pela Recepção aparece, lista vazia, sem tarifa na resposta, perfil interno → 403, cadastro pendente → 403
- [ ] 2.2 Implementar API-34 (`POST /portal/turnos`): `pacienteId` do corpo ignorado, origem `Portal`, 409 `turno.horario_ocupado`, 422 `turno.fora_da_janela`; testes de integração dos cenários de "Marcação de turno pelo portal" e de concorrência (2 requisições paralelas, só uma vence) e do vínculo automático com o controle `NaJanela` (HU-06)
- [ ] 2.3 Implementar API-36 (`POST /portal/turnos/{id}/cancelar`) com antecedência, 404 para turno alheio ou inexistente (resposta idêntica), 422 `turno.status_invalido`; testes de integração: dentro do prazo (controle volta a `NaJanela`), fora do prazo, antecedência alterada para 48 h, turno alheio
- [ ] 2.4 Implementar API-35 (`PUT /portal/turnos/{id}/reprogramar`) lendo a versão do turno no servidor, antecedência sobre o horário atual e regras de marcação no novo horário; testes de integração: válida (mesmo id, horário antigo livre), turno atual dentro do prazo, novo horário ocupado (original permanece), turno alheio → 404
- [ ] 2.5 Confirmar o contrato de erros (`application/problem+json` com `code`) e a auditoria das operações de turno do portal identificando a conta do paciente; teste de integração da trilha

## 3. Frontend do portal

- [ ] 3.1 Estender `PortalApi` com `meusTurnos`, `tipos`, `marcar`, `reprogramar` e `cancelar`; reutilizar `TurnosApi.horariosLivres` e `datas.ts`; testes Vitest com `HttpTestingController`
- [ ] 3.2 Criar `/portal/turnos` (próximos e anteriores, ações só quando `podeAlterar`, orientação de contato fora do prazo, cancelar com `DialogoService`) e atualizar `InicioPortal` (próximo turno e atalhos); testes Vitest incluindo a lista vazia e 422 de antecedência
- [ ] 3.3 Criar `/portal/turnos/novo` em passos (médico, tipo, data, horário, confirmação) com tratamento de 409 `turno.horario_ocupado` (recarrega horários) e de data sem horários; testes Vitest dos cenários de HU-06
- [ ] 3.4 Criar `/portal/turnos/:id/reprogramar` reutilizando o seletor de data/horário; testes Vitest dos cenários de HU-07
- [ ] 3.5 Registrar as rotas lazy sob `LayoutPortal` com `autenticadoPortalGuard`, `pacienteGuard` e `cadastroCompletoGuard`; verificar foco, rótulos, `LiveAnnouncer` e ausência de rolagem horizontal em 360 px

## 4. E2E e rastreabilidade

- [ ] 4.1 Escrever o E2E Playwright `portal-turnos.spec.ts` (**fluxo 2**, viewport 360 px): criar conta, confirmar pelo Mailpit, completar cadastro, marcar turno, vê-lo em "Meus turnos", reprogramar e cancelar; e a recusa de cancelar um turno a menos de 24 h
- [ ] 4.2 Atualizar o TDD: API-49 na tabela de interfaces, contratos de API-33 a API-36, nota do incremento 2b em §22.4 e matriz §21 (RF-22, RF-23, RN-08, HU-06, HU-07, HU-11 → testes reais); conferir que nada contradiz o PRD
- [ ] 4.3 Executar build, lint e todos os testes (backend, Vitest e E2E) verdes localmente e no CI; conferir os cenários Gherkin de HU-06, HU-07 e o passo "vê os turnos" da HU-11

## Workflow follow-up

- Atualizar a branch com a `main` e abrir o PR com `.github/pull_request_template.md` a partir de `feat/portal-turnos`, aplicando as labels existentes que sustentem o conteúdo (consultar antes).
- Sincronizar/arquivar a change (`openspec-sync-specs` / `openspec-archive-change`) após o merge.
- Fechar a Fase 2 com a tag `v1.1.0` quando o usuário autorizar.
