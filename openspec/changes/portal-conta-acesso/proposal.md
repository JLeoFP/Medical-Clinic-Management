## Why

A Fase 2 do roadmap (TDD §22.4, PRD v1.1, tag `v1.1.0`) abre o portal do paciente. Antes de marcar turnos, o paciente precisa de uma conta segura: criar a conta, confirmar o e-mail, ser vinculado ao cadastro feito pela clínica (ou se cadastrar) e recuperar a senha, sem que o portal revele quais e-mails estão cadastrados (RN-13). Este é o incremento **2a**; o **2b** (`portal-turnos`: RF-22, RF-23, API-33 a API-36, E2E fluxo 2) depende dele.

## What Changes

- **Criação de conta em duas etapas (DT-44):** API-06 recebe e-mail e senha e responde sempre 202 com a mesma mensagem; envia link de confirmação (conta nova ou ainda não confirmada) ou aviso "você já possui conta" com link de recuperação (RF-21, RN-13).
- **Confirmação e vínculo:** API-47 confirma o e-mail com o token do link (24 h) e vincula a conta ao paciente com o mesmo e-mail e sem conta; senão a conta fica com cadastro pendente (RN-14).
- **Autocadastro:** API-48 cria o paciente com origem `Portal` a partir dos dados do RF-01 (e-mail vem da conta); CPF ou e-mail já cadastrados → 422 genérico orientando procurar a recepção (RF-02, RN-16).
- **Login do paciente:** API-01 passa a exigir e-mail confirmado para o perfil Paciente (mesmo 401 genérico); API-01/API-02 passam a devolver `pacienteId` e `cadastroPendente` reais.
- **Recuperação de senha:** API-04 (sempre 202) e API-05 com link de 1 h e uso único, que revoga as sessões abertas (RF-24, RN-15).
- **Sincronização de e-mail (RN-17, CMP-02):** ao editar o e-mail em API-14, a Recepção atualiza também a conta vinculada; se o paciente ainda não tem conta e existe conta Paciente confirmada e pendente com o novo e-mail, ela é vinculada (HU-11, cenário do CPF já cadastrado).
- **E-mail (CMP-11, DT-24):** porta `IEmailSender` com `SmtpEmailSender` (MailKit); Mailpit em dev e Brevo por configuração; falha de envio só é registrada em log.
- **Rate limiting (DT-22):** limite por IP em login, cadastro, confirmação, esqueci-senha e redefinição → 429.
- **SPA:** área lazy `/portal` responsiva desde 360 px (RNF-05) com `/portal/entrar`, `/portal/cadastro`, `/portal/confirmar`, `/portal/completar-cadastro` e `/portal/inicio`; telas públicas `/recuperar-senha` e `/redefinir-senha`; redirecionamento por perfil (Paciente ↔ `/portal`, internos ↔ `/app`).

Fora desta change: marcação, cancelamento e reprogramação pelo portal, antecedência mínima e "meus turnos" (RF-22, RF-23, RN-08 → `portal-turnos`), incluindo o passo "ela vê no portal os turnos marcados pela clínica" da HU-11 e o E2E fluxo 2. Avisos automáticos (RF-38, v2).

## Capabilities

### New Capabilities
- `portal-conta-paciente`: criação de conta, confirmação de e-mail, vínculo por e-mail, cadastro pendente e autocadastro, e sincronização da conta quando a Recepção altera o e-mail do paciente.
- `recuperacao-senha`: solicitação e redefinição de senha por link de uso único com validade de 1 h.
- `envio-email`: envio de e-mails transacionais por SMTP com tolerância a falhas.

### Modified Capabilities
- `autenticacao-sessao`: login exige e-mail confirmado para o perfil Paciente, a sessão devolve `pacienteId`/`cadastroPendente` reais e os endpoints anônimos de autenticação ganham rate limiting.
- `spa-base`: área `/portal` lazy por perfil, telas públicas de recuperação de senha e redirecionamento por perfil após o login.

## Impact

- Backend: `AuthEndpoints` (API-04, API-05), novo `PortalEndpoints` (API-06, API-47, API-48), `ServicoAutenticacao`, `GestaoAcesso`, `EditarPacienteHandler`, `Paciente` (vínculo e origem Portal), provedor de token de confirmação de 24 h, `SmtpEmailSender`, rate limiter nativo. Sem migration nova: `pacientes.usuario_id`, `origem_cadastro` e `chaves_protecao_dados` já existem.
- Dependência nova: MailKit (já decidida em DT-24).
- Infra: `docker-compose.yml` aponta a API para o Mailpit; configuração `Smtp:*` e `Portal:UrlBase`.
- Frontend: `features/portal`, `features/recuperar-senha`, guards e `Entrar` (destino por perfil).
- Rastreabilidade: RF-02, RF-21, RF-24, RN-13 a RN-17, RNF-02, RNF-05, HU-11; DT-18, DT-22, DT-24, DT-44, DT-45; CMP-01, CMP-02, CMP-11; TDD §11.6, §12.1.
- Documentos: TDD §22.1/§22.4 atualizados para dividir a Fase 2 em 2a (`portal-conta-acesso`) e 2b (`portal-turnos`).
