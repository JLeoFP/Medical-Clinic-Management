using System.Collections.Concurrent;
using Clinica.Application.Common;

namespace Clinica.Api.IntegrationTests.Infra;

/// <summary>E-mail "enviado" pelo <see cref="EmailSenderFalso"/>.</summary>
/// <param name="Tipo">Confirmacao, ContaExistente ou Redefinicao.</param>
/// <param name="Destinatario">Endereço de destino.</param>
/// <param name="UsuarioId">Conta do link, quando há.</param>
/// <param name="Token">Token bruto do link, quando há.</param>
public sealed record EmailEnviado(string Tipo, string Destinatario, Guid? UsuarioId, string? Token);

/// <summary>Guarda os e-mails em memória para os testes lerem o token do link (HU-11).</summary>
public sealed class EmailSenderFalso : IEmailSender
{
    private readonly ConcurrentQueue<EmailEnviado> _enviados = new();

    /// <summary>Tudo o que foi enviado, na ordem.</summary>
    public IReadOnlyList<EmailEnviado> Enviados => [.. _enviados];

    /// <summary>Envios de um tipo para um destinatário (sem diferenciar maiúsculas).</summary>
    public IReadOnlyList<EmailEnviado> De(string tipo, string destinatario) =>
        [.. _enviados.Where(e => e.Tipo == tipo && string.Equals(e.Destinatario, destinatario, StringComparison.OrdinalIgnoreCase))];

    /// <inheritdoc />
    public Task EnviarConfirmacaoAsync(string destinatario, Guid usuarioId, string token, CancellationToken ct) =>
        Registrar(new("Confirmacao", destinatario, usuarioId, token));

    /// <inheritdoc />
    public Task EnviarContaExistenteAsync(string destinatario, CancellationToken ct) =>
        Registrar(new("ContaExistente", destinatario, null, null));

    /// <inheritdoc />
    public Task EnviarRedefinicaoAsync(string destinatario, Guid usuarioId, string token, CancellationToken ct) =>
        Registrar(new("Redefinicao", destinatario, usuarioId, token));

    private Task Registrar(EmailEnviado email)
    {
        _enviados.Enqueue(email);
        return Task.CompletedTask;
    }
}
