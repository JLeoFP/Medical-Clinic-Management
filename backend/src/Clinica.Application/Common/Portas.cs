using Clinica.Domain.Auditoria;

namespace Clinica.Application.Common;

/// <summary>Usuário autenticado da requisição corrente.</summary>
public interface IUsuarioAtual
{
    /// <summary>Id do usuário; nulo quando anônimo.</summary>
    Guid? Id { get; }

    /// <summary>Perfil principal; nulo quando anônimo.</summary>
    string? Perfil { get; }

    /// <summary>IP de origem da requisição.</summary>
    string? Ip { get; }

    /// <summary>Identificador de correlação da requisição.</summary>
    string? CorrelationId { get; }
}

/// <summary>Executa um bloco em uma transação de banco única.</summary>
public interface ITransacao
{
    /// <summary>Executa <paramref name="acao"/> e confirma somente se concluir sem exceção.</summary>
    Task<T> ExecutarAsync<T>(Func<Task<T>> acao, CancellationToken ct);
}

/// <summary>
/// Porta de envio dos e-mails transacionais do portal (CMP-11, DT-24). Implementações não lançam exceção por falha de
/// entrega: a falha é registrada em log e a resposta da API não muda (RN-13).
/// </summary>
public interface IEmailSender
{
    /// <summary>Envia o link de confirmação do e-mail da conta (RF-21).</summary>
    /// <param name="destinatario">E-mail da conta.</param>
    /// <param name="usuarioId">Conta a confirmar.</param>
    /// <param name="token">Token do Identity, sem codificação de URL.</param>
    /// <param name="ct">Cancelamento.</param>
    Task EnviarConfirmacaoAsync(string destinatario, Guid usuarioId, string token, CancellationToken ct);

    /// <summary>Avisa que o e-mail já possui conta e aponta a recuperação de senha (RN-13).</summary>
    /// <param name="destinatario">E-mail da conta.</param>
    /// <param name="ct">Cancelamento.</param>
    Task EnviarContaExistenteAsync(string destinatario, CancellationToken ct);

    /// <summary>Envia o link de redefinição de senha (RF-24, RN-15).</summary>
    /// <param name="destinatario">E-mail da conta.</param>
    /// <param name="usuarioId">Conta cuja senha será redefinida.</param>
    /// <param name="token">Token do Identity, sem codificação de URL.</param>
    /// <param name="ct">Cancelamento.</param>
    Task EnviarRedefinicaoAsync(string destinatario, Guid usuarioId, string token, CancellationToken ct);
}

/// <summary>Porta de gravação da trilha de auditoria; cada chamada persiste por conta própria.</summary>
public interface IAuditoria
{
    /// <summary>Grava um registro, independentemente da transação do caso de uso.</summary>
    Task RegistrarAsync(
        AcaoAuditoria acao,
        string entidade,
        Guid? usuarioId = null,
        string? perfil = null,
        Guid? entidadeId = null,
        Guid? pacienteId = null,
        CancellationToken ct = default);
}
