# Tasks

> Origem: TDD-001 §22.4, incremento 2a (Fase 2, PRD v1.1). Branch: `feat/portal-conta-acesso`. Pré-requisito: Fase 1 (`v1.0.0`). O incremento 2b (`portal-turnos`) depende deste.

## 1. E-mail e infraestrutura de acesso

- [x] 1.1 Adicionar MailKit em `Directory.Packages.props`, a porta `IEmailSender` (confirmação, conta existente, redefinição) e `SmtpEmailSender` com `Smtp:*`, `Portal:UrlBase` e timeout de 10 s que só registra a falha em log; teste unitário de montagem dos links e de falha SMTP sem exceção propagada
- [x] 1.2 Configurar a API do `docker-compose.yml` e o `appsettings.Development.json` para o Mailpit; verificar `docker compose up` e um envio manual visível em `http://localhost:8025`
- [x] 1.3 Registrar o `EmailSenderFalso` no `ApiFactory` (guarda mensagens e links) e o rate limiter nativo com policy `acesso` (429 `seguranca.limite_excedido` + `Retry-After`, limite configurável e elevado nos testes); teste de integração com limite baixo em API-01 e de que endpoint não limitado nunca devolve 429
- [x] 1.4 Criar `RequisicaoInvalidaException` (400) mapeada no `TratadorDeExcecoes`, o provedor de token de confirmação de 24 h e `TokenLifespan` de 1 h na redefinição; teste unitário do mapeamento

## 2. Conta do portal (API-06, API-47, login e sessão)

- [x] 2.1 Implementar `IContasPortal` e API-06 (`POST /portal/cadastro`, sempre 202, senha validada antes do e-mail); testes de integração: e-mail novo cria conta não confirmada e envia confirmação, conta confirmada recebe aviso com link de recuperação, conta não confirmada recebe nova confirmação, corpos 202 idênticos, senha fraca → 400 igual para qualquer e-mail
- [x] 2.2 Implementar API-47 (`POST /portal/cadastro/confirmar`) com `Paciente.VincularConta` (teste unitário) e auditoria; testes de integração: Ana é vinculada (`cadastroPendente: false`), Bruno fica pendente, token inválido/vencido → 400 `portal.link_invalido` (o Identity mede a validade com o relógio do sistema, não com o `TimeProvider`: o vencimento é testado encurtando `TokenLifespan` para 1 s, e as validades de 1 h e 24 h são verificadas em `TokensContaTests`)
- [x] 2.3 Ajustar `ServicoAutenticacao`: Paciente sem e-mail confirmado → 401 genérico; `pacienteId` e `cadastroPendente` reais em API-01/API-02; testes de integração dos três casos e regressão dos testes de login interno

## 3. Autocadastro e sincronização de e-mail (API-48, API-14)

- [x] 3.1 Implementar `Paciente.AutoCadastrar` (origem `Portal`, conta vinculada; teste unitário) e API-48 (`POST /portal/meu-cadastro`, policy Paciente); testes de integração: Bruno cria cadastro com o e-mail da conta (201) e a sessão deixa de estar pendente, CPF de outro paciente → 422 `portal.cadastro_nao_concluido` sem dados do existente, conta já vinculada → 409, perfis internos → 403
- [x] 3.2 Sincronizar a conta em `CadastrarPacienteHandler` e `EditarPacienteHandler` (RN-14, RN-17) e remover a observação "entra na Fase 2" do código; testes de integração: e-mail da conta vinculada muda (login com o novo, antigo falha, sessões revogadas), cenário HU-11 do CPF já cadastrado (Recepção troca o e-mail e a conta pendente é vinculada), cadastro novo com e-mail de conta pendente vincula, e-mail de outra conta → 409 sem alteração

## 4. Recuperação de senha (API-04, API-05)

- [x] 4.1 Implementar API-04 (`POST /auth/esqueci-senha`, sempre 202) e API-05 (`POST /auth/redefinir-senha`, revoga sessões e zera lockout) com auditoria; testes de integração: e-mail ativo recebe link, e-mail inexistente e usuário desativado → mesmo 202 sem envio, redefinição válida (nova senha entra, antiga não), reuso → 400 `auth.link_invalido`, link vencido → 400 (validade encurtada para 1 s, como em 2.2), conta não confirmada → 202 sem envio, sessão aberta → 401 e bloqueio por falhas encerrado, senha fraca → 400 e link ainda válido, token de outra conta → 400

## 5. Frontend do portal

- [ ] 5.1 Criar `pacienteGuard` e `internoGuard`, tornar `autenticadoGuard` e o 401 do `errorInterceptor` cientes da área (`/entrar` × `/portal/entrar`) e fazer `Entrar` navegar pelo perfil; testes Vitest dos guards (Paciente em `/app` → `/portal/inicio`, interno em `/portal` → `/app/inicio`, pendente → completar cadastro) e do destino do login
- [ ] 5.2 Criar `portalRoutes` lazy com layout mobile-first, `/portal/entrar`, `/portal/cadastro` (mensagem genérica) e `/portal/confirmar` (pendente × vinculado × link inválido) e `/portal/inicio`; testes Vitest das três telas com `HttpTestingController`
- [ ] 5.3 Extrair a definição de campos/validadores de `paciente-form.ts` e criar `/portal/completar-cadastro` (e-mail só leitura; 201 → `AuthStore.restaurar()` → `/portal/inicio`; 422 genérico); testes Vitest e regressão do formulário interno
- [ ] 5.4 Criar `/recuperar-senha` e `/redefinir-senha` com links nos dois logins; testes Vitest (mensagem idêntica, sucesso, `auth.link_invalido`)
- [ ] 5.5 Verificar acessibilidade (rótulos, foco no primeiro erro, `LiveAnnouncer`) e ausência de rolagem horizontal em 360 px com um E2E Playwright `portal-conta.spec.ts`: cria conta, lê o link do Mailpit, confirma, completa o cadastro e chega a `/portal/inicio` em viewport 360 px

## 6. Rastreabilidade e verificação

- [ ] 6.1 Atualizar o TDD: matriz §21 (RF-21, RF-24, RN-13 a RN-17 → testes reais), contratos de API-04 a API-06, API-47, API-48 com códigos de erro (`portal.link_invalido`, `auth.link_invalido`, `portal.cadastro_nao_concluido`, `seguranca.limite_excedido`) e configuração `Smtp:*`/`Portal:UrlBase`; conferir que nada contradiz o PRD
- [ ] 6.2 Executar build, lint e todos os testes (backend, Vitest e E2E) verdes localmente e no CI; conferir os cenários Gherkin da HU-11 cobertos por este incremento

## Workflow follow-up

- Atualizar a branch com a `main` e abrir o PR com `.github/pull_request_template.md` a partir de `feat/portal-conta-acesso` após build e testes verdes.
- Sincronizar/arquivar a change (`openspec-sync-specs` / `openspec-archive-change`) após o merge.
- Propor a change `portal-turnos` (incremento 2b) a partir da `main` atualizada.
