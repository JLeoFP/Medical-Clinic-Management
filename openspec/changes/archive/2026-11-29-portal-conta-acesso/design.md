# Design

## Context

CMP-01, CMP-02 e CMP-11 (TDD §8.1, §8.2, §8.11), fluxo §11.6 e DT-44. Já existe, da Fase 0/1:
- Identity com `Usuario` (`EmailConfirmed`, `Ativo`), perfil `Paciente` semeado, sessões no servidor (`SessaoTicketStore`) e `GestaoAcesso.RevogarSessoesAsync`.
- Data Protection persistido em `identidade.chaves_protecao_dados` (`PersistKeysToDbContext`).
- `Paciente.UsuarioId` e `OrigemCadastro.Portal` mapeados em `pacientes` (sem migration nova).
- `ServicoAutenticacao.ParaDtoAsync` devolve sempre `PacienteId: null` e `CadastroPendente: false`; `EditarPacienteHandler` não sincroniza conta.
- Policy `Paciente` registrada; filtro anti-CSRF aplicado a todo `POST` em `/api/v1`, inclusive os anônimos.
- `docker-compose.yml` já sobe o Mailpit (SMTP 1025), mas a API não o usa.

## Goals / Non-Goals

**Goals:** cenários da HU-11 (exceto "vê os turnos") verdes em integração com e-mail falso; nenhuma resposta HTTP que diferencie e-mail existente de inexistente.

**Non-Goals:** turnos no portal (`portal-turnos`); igualar o tempo de resposta entre e-mail existente e inexistente; reenvio de confirmação por tela própria (o próprio cadastro reenvia); alteração de senha logada pelo paciente.

## Decisions

1. **Endpoints.** API-04 e API-05 em `AuthEndpoints`; API-06, API-47 e API-48 em `PortalEndpoints` novo (grupo `/portal`). Handlers MediatR em `Clinica.Application/Portal` (comandos) chamando uma porta `IContasPortal` implementada em `Infrastructure/Identity` (estende o padrão `IServicoAutenticacao`/`IGestaoAcesso`). Alternativa descartada: chamar `UserManager` na Application — quebraria a separação de camadas existente.
2. **Tokens (DT-44).** Redefinição: `DataProtectorTokenProvider` padrão com `TokenLifespan = 1 h`; o `ResetPasswordAsync` troca o security stamp, o que invalida o link após o uso (RN-15). Confirmação: provedor dedicado `ConfirmacaoEmailTokenProvider` (subclasse de `DataProtectorTokenProvider` com opções próprias de 24 h) registrado em `Tokens.EmailConfirmationTokenProvider`. Os links levam `u=<usuarioId>&token=<token url-safe>`; o e-mail nunca vai na URL. Token inválido/vencido → nova `RequisicaoInvalidaException` (400, `portal.link_invalido` / `auth.link_invalido`) em `ErrosDeAplicacao.cs`, mapeada no `TratadorDeExcecoes`, já que `DomainException` responde 422.
3. **API-06 (sempre 202).** Normaliza o e-mail (minúsculas, como RN-09). Conta inexistente → cria `Usuario` (perfil Paciente, `EmailConfirmed=false`, `Nome` = parte local do e-mail até haver cadastro) e envia confirmação; conta não confirmada → substitui a senha pela última informada (o security stamp muda e invalida links anteriores) e reenvia confirmação, o que impede que quem se cadastrou primeiro com o e-mail de outra pessoa mantenha uma senha conhecida depois que o dono confirmar; conta confirmada → aviso com link de recuperação. Validação da senha ocorre antes de consultar o e-mail (FluentValidation com a mesma regra do Identity), então o 400 não depende do e-mail. Falha de `CreateAsync` por corrida de e-mail único é tratada como "já existe" (mesmo 202).
4. **API-47 (vínculo).** Em uma transação: `ConfirmEmailAsync`; busca paciente com o mesmo e-mail e `UsuarioId == null`; se houver, `paciente.VincularConta(usuarioId)` (método de domínio novo, recusa se já vinculado) e `Nome` da conta passa a "Nome Sobrenome". Índice UNIQUE de `usuario_id` protege a corrida.
5. **Cadastro pendente.** Derivado, não persistido: perfil Paciente e nenhuma linha em `pacientes.usuario_id` (TDD §9). `ParaDtoAsync` passa a consultar `pacientes` e preencher `PacienteId`/`CadastroPendente`. Login (`EntrarAsync`) recusa Paciente sem `EmailConfirmed` antes do `PasswordSignInAsync`, devolvendo `null` (mesmo 401; não conta falha de lockout — aceitável).
6. **API-48.** Policy `Paciente` + verificação de cadastro pendente no handler (409 `portal.cadastro_ja_concluido` se já vinculado). Reutiliza `DadosPaciente`/`DadosPacienteValidator` e `PacienteMapeamento.Novo`, com `Email` substituído pelo e-mail da conta. Um novo construtor/fábrica `Paciente.AutoCadastrar(...)` define `OrigemCadastro.Portal` e `UsuarioId`. Unicidade: as mesmas checagens de `GarantirUnicidadeAsync`, mas qualquer conflito vira `DomainException("portal.cadastro_nao_concluido", "Não foi possível concluir o cadastro. Procure a recepção da clínica.")` (422, RN-16); violação de índice único concorrente cai no 409 genérico existente — aceitável, sem revelar o dado. O corpo do comando ignora `email` (o tipo do comando no endpoint não o expõe).
7. **Sincronização em API-12 e API-14 (RN-14, RN-17).** `CadastrarPacienteHandler` (sempre) e `EditarPacienteHandler` (quando o e-mail mudou) chamam `IContasPortal.SincronizarContaAsync(paciente, ct)` dentro da transação do comando: com conta vinculada → troca e-mail e login da conta (mantém `EmailConfirmed=true`, pois a Recepção confirma o e-mail com o paciente — mitigação do PRD) e revoga as sessões, com `ConflitoException("paciente.email_duplicado")` se outra conta já usa o e-mail; sem conta → se existir conta Paciente confirmada e pendente com o e-mail, vincula; qualquer outro caso (conta interna, não confirmada ou inexistente) não faz nada, como na Fase 1 (a conta não confirmada se vincula sozinha em API-47). As tabelas do Identity estão no mesmo `ClinicaDbContext`, então a transação é única.
8. **E-mail (DT-24).** Porta `IEmailSender` em `Application/Common` com métodos por tipo de mensagem (`EnviarConfirmacaoAsync`, `EnviarContaExistenteAsync`, `EnviarRedefinicaoAsync`) — corpo texto simples pt-BR montado em `SmtpEmailSender` (MailKit, STARTTLS quando `Smtp:UsarTls`). Configuração `Smtp:{Host,Porta,Usuario,Senha,Remetente,UsarTls}` e `Portal:UrlBase`. O envio ocorre após o commit da transação; exceção ou timeout de 10 s → `LogWarning` sem token e sem corpo. Testes: `ApiFactory` substitui por `EmailSenderFalso` que guarda as mensagens (inclusive o link) para os testes extraírem o token.
9. **Rate limiting (DT-22).** `AddRateLimiter` nativo com policy `acesso` (janela fixa por IP, `Seguranca:LimiteAcesso:{Permitidas=10,JanelaSegundos=60}`), `RequireRateLimiting("acesso")` nos cinco endpoints e `OnRejected` escrevendo ProblemDetails 429 `seguranca.limite_excedido` + `Retry-After`. O `ApiFactory` eleva o limite; um teste dedicado usa limite baixo.
10. **Auditoria.** Criação e confirmação de conta, vínculo, autocadastro e redefinição de senha registrados com `IAuditoria` (`Criacao`/`Alteracao`, entidade `Usuario`/`Paciente`); o paciente criado por API-48 já é auditado pelo interceptor (`IAuditavel`). Nunca registrar token ou senha.
11. **Frontend.**
    - Rotas: `portal` (lazy `portalRoutes`) com filhos públicos `entrar` (reusa `Entrar`), `cadastro`, `confirmar` e filhos do Paciente `inicio`, `completar-cadastro` sob `canMatch: [pacienteGuard]`; públicas `recuperar-senha` e `redefinir-senha` na raiz.
    - Guards: `autenticadoGuard` passa a receber a URL de login da área; `/app` ganha `internoGuard` (Paciente → `/portal/inicio`); `pacienteGuard` (interno → `/app/inicio`; pendente → `/portal/completar-cadastro`, exceto nessa rota). `Entrar` escolhe o destino pelo perfil e só aceita `returnUrl` da área do usuário; o `errorInterceptor` (401) leva ao login da área da URL atual.
    - `/portal/inicio`: saudação, link "sair" e espaço para "meus turnos" que a `portal-turnos` substitui.
    - Completar cadastro: componente novo que reaproveita a definição de campos e validadores de `paciente-form.ts` (extraídos para export compartilhado), sem o e-mail; após 201, `AuthStore.restaurar()`.
    - Layout do portal: coluna única mobile-first (Tailwind), sem o menu de `LayoutApp`.

## Risks / Trade-offs

- [Tempo de resposta revela existência (API-04 envia e-mail só se a conta existe)] → aceito para a demonstração (Non-Goal); o rate limiting reduz a sondagem. Upgrade possível: enfileirar o envio e responder antes.
- [Contas que nunca confirmam ficam no banco] → volume irrelevante (DT-44); confirmação reenviada pelo próprio cadastro.
- [Rate limiting por IP atrás do CloudFront vê o IP do proxy] → a Fase 5 configura `ForwardedHeaders`; até lá, o ambiente local usa IP direto.
- [Recepção troca o e-mail para um endereço errado] → a conta vinculada passa a entrar pelo endereço novo; mitigação do PRD (confirmar e-mail no atendimento) e auditoria da alteração.
- [Lockout não conta tentativas de Paciente não confirmado] → a conta não entra de qualquer forma; rate limiting cobre força bruta.

## Migration Plan

Sem migration de banco. Implantação: configurar `Smtp:*` e `Portal:UrlBase` (Mailpit no compose; Brevo via segredos na Fase 5). Rollback: reverter o deploy; contas Paciente criadas permanecem e não afetam os perfis internos.
