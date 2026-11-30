## Context

O incremento 2a entregou conta, login do perfil Paciente (policy `Paciente`), `pacientes.usuario_id`, `LayoutPortal`, `PortalApi` e os guards do portal. Já existem no backend `MarcarTurnoHandler`, `ReprogramarTurnoHandler`, `CancelarTurnoHandler`, `ObterHorariosLivresHandler` (API-28, policy `HorariosLivres` que aceita Paciente), `OrigemTurno.Portal`, o evento `TurnoAgendado`/`TurnoCancelado` que já atualiza o controle (CMP-05) e o parâmetro `antecedencia_cancelamento_horas` (API-45). `GET /medicos` (API-23) exige apenas autenticação. Falta o que é específico do paciente: listar só os turnos dele, impedir que aja sobre turnos alheios, aplicar a antecedência (RN-08) e as telas.

Origem: RF-13, RF-17, RF-19, RF-22, RF-23, RN-01, RN-08, HU-06, HU-07, HU-11; TDD §8.4 (CMP-04), §22.4 (2b), DT-14 (índice único parcial), DT-45 (sessão por cookie).

## Goals / Non-Goals

**Goals:**
- API-33 a API-36 e API-49 com isolamento por paciente, sem repetir regras de marcação.
- Antecedência mínima aplicada no servidor (a SPA só reflete).
- Telas mobile-first de lista, marcação em passos, cancelamento e reprogramação.
- E2E fluxo 2 completo em 360 px.

**Non-Goals:**
- Avisos automáticos, pagamento, edição de dados cadastrais pelo paciente, lista de espera.
- Mudar o modelo de dados (nenhuma migration) ou as regras de marcação da Recepção.

## Decisions

**D1 — Uma só cópia da regra de horário, com extração mínima.** Apenas a validação do novo horário (slot da agenda/janela/passado via `CalculadoraHorarios.ValidarMarcacao` e ocupação via `ITurnos.HorarioOcupadoAsync` com `excetoId`) sai dos handlers de API-30/API-31 para um método compartilhado `ValidarNovoHorarioAsync(medico, inicio, excetoId)`, que devolve a duração. Carga das entidades, checagem de médico/tipo ativos, `InformarVersao`, criação/alteração do `Turno` e transação permanecem em cada handler, na ordem atual. Os comandos do portal (`MarcarTurnoPortalCommand`, `ReprogramarTurnoPortalCommand`, `CancelarTurnoPortalCommand`) têm handlers próprios que usam esse método e acrescentam paciente da sessão, 404 para turno alheio e antecedência; cada um roda em uma única transação. Antes da extração, testes de caracterização fixam o comportamento atual (ordem dos erros, `excetoId`, vínculo com o controle). Alternativas descartadas: (a) duplicar as validações no portal — duas cópias de RF-17/RF-19 que podem divergir; (b) reenviar os comandos da Recepção por `ISender` de dentro do comando do portal — `TransacaoEf` abre uma transação por comando e a transação aninhada falha no EF Core; (c) serviço que absorve todo o fluxo dos handlers — mexe em `InformarVersao` e na transação sem necessidade.

**D2 — Paciente sempre derivado da conta autenticada.** `IPacientes` ganha `ObterPorUsuarioAsync(usuarioId)`; o `usuarioId` vem de `IUsuarioAtual.Id` (a mesma sessão de API-48). Nada de `pacienteId` no corpo (ignorado) nem na rota. Conta sem paciente vinculado (cadastro pendente) → 403 `portal.cadastro_pendente`. Alternativa: confiar na claim `pacienteId` — descartada, pois a claim pode ficar defasada após sincronização de e-mail.

**D3 — Turno alheio responde 404.** Cancelar/reprogramar busca o turno e compara `PacienteId`; se não for do paciente, mesma resposta que turno inexistente (`NaoEncontradoException`), para não revelar a existência de turnos (alinhado a RN-13). Os testes cobrem 404 igual para inexistente e alheio.

**D4 — Antecedência no domínio, parâmetro lido por `IParametros`.** Nova regra `Turno.ExigirAntecedencia(agora, horas)` lança `DomainException("turno.antecedencia_insuficiente", "… entre em contato com a clínica.")` (422, código já previsto no TDD) quando `Inicio - agora < horas`. É verificada em cancelar e reprogramar pelo portal, sempre sobre o início **atual**; na Recepção não se aplica (comportamento atual preservado). Limite inclusivo: exatamente 24 h é permitido (`≥`). A API-33 devolve `podeAlterar` calculado com a mesma regra para a SPA esconder as ações; é só conveniência, o servidor revalida.

**D5 — Tipo de atendimento escolhido pelo paciente (API-49).** `GET /portal/tipos-atendimento`, policy `Paciente`, devolve `{id, nome}` dos ativos, sem tarifa; evita abrir API-37 (que traz tarifa) ao paciente. Decisão do usuário em 2026-11-29. Alternativas descartadas: parâmetro de tipo padrão (migration e tela de parâmetros) e tipo fixo "Consulta" por nome (frágil).

**D6 — Médicos e horários livres reutilizados.** O portal usa API-23 e API-28 como estão; nenhuma mudança de contrato. API-28 já valida janela e médico ativo. A SPA reenvia o horário livre exatamente como recebido (com deslocamento `-03:00`), igual à agenda interna.

**D7 — Concorrência.** A garantia final continua sendo o índice único parcial `(medico_id, inicio)` (DT-14); a violação já é traduzida em 409 `turno.horario_ocupado`. Na reprogramação a `versao` (`xmin`) do turno é lida pelo servidor dentro da mesma transação (o paciente não envia `versao`: o turno é relido, a antecedência é checada e o novo horário gravado na mesma transação), o que simplifica o contrato do portal. Risco aceito: duas abas do mesmo paciente competindo — a segunda recebe 409/422 normal.

**D8 — Frontend.** Rotas lazy `/portal/turnos` e `/portal/turnos/novo` sob `LayoutPortal`, com os guards do 2a (`autenticadoPortalGuard`, `pacienteGuard`, `cadastroCompletoGuard`). Reprogramação reaproveita o seletor de data/horário da marcação em um componente compartilhado dentro de `features/portal`; `datas.ts` e `TurnosApi.horariosLivres` são reutilizados. Cancelar usa `DialogoService` (confirmação). Reprogramar fica em `/portal/turnos/:id/reprogramar` (rota, não diálogo, por causa de 360 px). `InicioPortal` passa a mostrar o próximo turno e atalhos.

**D9 — Auditoria.** As operações de turno já são auditadas pelo interceptor (DT-19); nenhuma ação nova de auditoria é criada. O E2E e os testes conferem que o registro identifica a conta do paciente.

## Risks / Trade-offs

- [Refatorar handlers pode quebrar a Recepção: ordem dos erros, perda do `excetoId`, versão ou transação] → D1 extrai só a validação de horário; testes de caracterização escritos antes e testes de API-28 a API-32 inalterados como rede de segurança (se for preciso editar um teste existente, é regressão).
- [Relógio do servidor × `TimeProvider`: o limite de antecedência depende de `RelogioClinica`] → usar sempre `relogio.AgoraUtc`; testes avançam o `TimeProvider` falso; E2E usa turno distante (> 24 h) para o caminho feliz e um teste de integração para o limite.
- [Paciente marca vários turnos/segura horários] → limite não previsto no PRD; fica fora (o rate limiting de DT-22 não cobre estas rotas autenticadas). Registrado como possível melhoria, não se inventa regra.
- [Cancelamento libera horário e dispara reação do controle na mesma transação] → comportamento já testado no 1d; repetir um cenário pelo portal.
- [Mensagem de antecedência revela política da clínica] → é a orientação exigida pela HU-07, sem dado pessoal.

## Migration Plan

Sem migration nem mudança de configuração. Publicação junto com a tag `v1.1.0` ao fim da Fase 2. Reversão: reverter o PR; nenhum dado novo é criado além de turnos comuns com origem `Portal`.

## Open Questions

Nenhuma. Pontos assumidos: limite de antecedência inclusivo (`≥`); paciente não envia `versao`; sem limite de turnos futuros por paciente (não previsto no PRD).
