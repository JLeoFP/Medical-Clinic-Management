using Clinica.Application.Common;
using MailKit; // MailKit 5: SendAsync(MimeMessage) é método de extensão deste namespace.
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Clinica.Infrastructure.Email;

/// <summary>Configuração do servidor SMTP (seção <c>Smtp</c>); sem <see cref="Host"/> nenhum e-mail é enviado.</summary>
public sealed class OpcoesSmtp
{
    /// <summary>Servidor SMTP (Mailpit em dev, Brevo em produção — DT-24); vazio desliga o envio.</summary>
    public string? Host { get; set; }

    /// <summary>Porta (587 com STARTTLS; a 25 é bloqueada na EC2).</summary>
    public int Porta { get; set; } = 587;

    /// <summary>Usuário de autenticação; vazio dispensa autenticação.</summary>
    public string? Usuario { get; set; }

    /// <summary>Senha de autenticação (segredo, DT-20).</summary>
    public string? Senha { get; set; }

    /// <summary>Remetente, com nome opcional (<c>Nome &lt;endereco&gt;</c>); em produção deve ser verificado no provedor.</summary>
    public string Remetente { get; set; } = "Clínica <nao-responder@clinica.local>";

    /// <summary>Usa STARTTLS; desligado apenas no Mailpit local.</summary>
    public bool UsarTls { get; set; } = true;

    /// <summary>Tempo máximo, em segundos, para conectar, autenticar e enviar.</summary>
    public int TimeoutSegundos { get; set; } = 10;
}

/// <summary>Configuração do portal (seção <c>Portal</c>).</summary>
public sealed class OpcoesPortal
{
    /// <summary>URL base da SPA, sem barra final, usada nos links dos e-mails.</summary>
    public string UrlBase { get; set; } = "http://localhost:4200";
}

/// <summary>Assunto e corpo (texto simples, pt-BR) de um e-mail transacional.</summary>
/// <param name="Assunto">Assunto.</param>
/// <param name="Corpo">Corpo; nunca contém senha nem dados do cadastro do paciente.</param>
public sealed record MensagemEmail(string Assunto, string Corpo);

/// <summary>Textos e links dos e-mails do portal.</summary>
public static class ModelosEmail
{
    /// <summary>Link da SPA para confirmar o e-mail; o token vai codificado e o e-mail nunca vai na URL.</summary>
    public static string LinkConfirmacao(string urlBase, Guid usuarioId, string token) =>
        $"{urlBase.TrimEnd('/')}/portal/confirmar?u={usuarioId}&token={Uri.EscapeDataString(token)}";

    /// <summary>Link da SPA para definir a nova senha.</summary>
    public static string LinkRedefinicao(string urlBase, Guid usuarioId, string token) =>
        $"{urlBase.TrimEnd('/')}/redefinir-senha?u={usuarioId}&token={Uri.EscapeDataString(token)}";

    /// <summary>Link da SPA para solicitar a recuperação de senha.</summary>
    public static string LinkRecuperacao(string urlBase) => $"{urlBase.TrimEnd('/')}/recuperar-senha";

    /// <summary>E-mail de confirmação de conta (validade de 24 h).</summary>
    public static MensagemEmail Confirmacao(string link) => new(
        "Confirme seu e-mail",
        "Olá!\n\nRecebemos um pedido para criar uma conta no portal da clínica com este e-mail. " +
        $"Para confirmar, abra o link abaixo em até 24 horas:\n\n{link}\n\n" +
        "Se você não fez esse pedido, ignore esta mensagem.");

    /// <summary>Aviso de conta já existente (RN-13), com o link de recuperação de senha.</summary>
    public static MensagemEmail ContaExistente(string link) => new(
        "Você já possui uma conta",
        "Olá!\n\nAlguém tentou criar uma conta no portal da clínica com este e-mail, que já possui conta. " +
        $"Se foi você e esqueceu a senha, defina uma nova pelo link:\n\n{link}\n\n" +
        "Se não foi você, ignore esta mensagem.");

    /// <summary>E-mail de redefinição de senha (validade de 1 h, uso único — RN-15).</summary>
    public static MensagemEmail Redefinicao(string link) => new(
        "Redefinição de senha",
        "Olá!\n\nRecebemos um pedido para redefinir a senha da sua conta. " +
        $"Abra o link abaixo em até 1 hora (ele só pode ser usado uma vez):\n\n{link}\n\n" +
        "Se você não fez esse pedido, ignore esta mensagem; sua senha continua a mesma.");
}

/// <summary>Envia os e-mails do portal por SMTP com MailKit (DT-24); falhas viram log, nunca exceção (RN-13).</summary>
public sealed class SmtpEmailSender(IOptions<OpcoesSmtp> smtp, IOptions<OpcoesPortal> portal, ILogger<SmtpEmailSender> log) : IEmailSender
{
    /// <inheritdoc />
    public Task EnviarConfirmacaoAsync(string destinatario, Guid usuarioId, string token, CancellationToken ct) =>
        EnviarAsync(destinatario, "confirmação", ModelosEmail.Confirmacao(ModelosEmail.LinkConfirmacao(portal.Value.UrlBase, usuarioId, token)), ct);

    /// <inheritdoc />
    public Task EnviarContaExistenteAsync(string destinatario, CancellationToken ct) =>
        EnviarAsync(destinatario, "conta existente", ModelosEmail.ContaExistente(ModelosEmail.LinkRecuperacao(portal.Value.UrlBase)), ct);

    /// <inheritdoc />
    public Task EnviarRedefinicaoAsync(string destinatario, Guid usuarioId, string token, CancellationToken ct) =>
        EnviarAsync(destinatario, "redefinição de senha", ModelosEmail.Redefinicao(ModelosEmail.LinkRedefinicao(portal.Value.UrlBase, usuarioId, token)), ct);

    // shortcut: o envio é síncrono, então o tempo de resposta de API-04/API-06 pode revelar se o e-mail existe; enfileirar o envio se a sondagem virar risco (TDD §23).
    private async Task EnviarAsync(string destinatario, string tipo, MensagemEmail mensagem, CancellationToken ct)
    {
        var o = smtp.Value;
        if (string.IsNullOrWhiteSpace(o.Host))
        {
            log.LogWarning("SMTP não configurado: e-mail de {Tipo} não enviado.", tipo);
            return;
        }

        try
        {
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limite.CancelAfter(TimeSpan.FromSeconds(o.TimeoutSegundos));

            var mime = new MimeMessage { Subject = mensagem.Assunto, Body = new TextPart("plain") { Text = mensagem.Corpo } };
            mime.From.Add(MailboxAddress.Parse(o.Remetente));
            mime.To.Add(MailboxAddress.Parse(destinatario));

            using var cliente = new SmtpClient();
            await cliente.ConnectAsync(o.Host, o.Porta, o.UsarTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None, limite.Token);
            if (!string.IsNullOrEmpty(o.Usuario))
            {
                await cliente.AuthenticateAsync(o.Usuario, o.Senha ?? string.Empty, limite.Token);
            }

            await cliente.SendAsync(mime, limite.Token);
            await cliente.DisconnectAsync(true, limite.Token);
        }
        catch (Exception ex)
        {
            // Sem destinatário, corpo nem token no log (RNF-01); o CorrelationId vem do LogContext.
            log.LogWarning(ex, "Falha ao enviar e-mail de {Tipo}.", tipo);
        }
    }
}
