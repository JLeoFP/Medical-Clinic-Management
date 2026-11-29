using Clinica.Application.Common;
using Clinica.Domain.Auditoria;
using FluentValidation;
using MediatR;

namespace Clinica.Application.Auth;

/// <summary>Mensagens da recuperação de senha; iguais para qualquer e-mail (RN-13).</summary>
public static class MensagensRecuperacao
{
    /// <summary>Corpo do 202 de API-04.</summary>
    public const string Solicitada = "Se o e-mail estiver cadastrado, enviamos um link para definir uma nova senha.";

    /// <summary>Detalhe do 400 de API-05 com link inválido, vencido ou já usado.</summary>
    public const string LinkInvalido = "O link expirou ou já foi usado. Solicite um novo link de recuperação.";
}

/// <summary>Porta da recuperação de senha, implementada com Identity na infraestrutura (CMP-01).</summary>
public interface IRecuperacaoSenha
{
    /// <summary>Envia o link de redefinição se o e-mail é de uma conta ativa e confirmada; nunca informa se enviou (RN-13).</summary>
    Task SolicitarAsync(string email, CancellationToken ct);

    /// <summary>
    /// Redefine a senha com o token do link (1 h, uso único), revoga as sessões da conta e encerra o bloqueio por falhas.
    /// </summary>
    /// <returns>Perfil da conta, para a auditoria.</returns>
    /// <exception cref="RequisicaoInvalidaException"><c>auth.link_invalido</c> para token inválido, vencido, já usado ou conta inativa.</exception>
    /// <exception cref="FluentValidation.ValidationException">Nova senha fora da política (campo <c>NovaSenha</c>); o link continua válido.</exception>
    Task<string?> RedefinirAsync(Guid usuarioId, string token, string novaSenha, CancellationToken ct);
}

/// <summary>API-04: pede o link de redefinição de senha. Não é transacional: o e-mail só sai depois de o token existir.</summary>
/// <param name="Email">E-mail da conta.</param>
public sealed record SolicitarRecuperacaoSenhaCommand(string Email) : IRequest;

/// <summary>Valida o formato do e-mail.</summary>
public sealed class SolicitarRecuperacaoSenhaValidator : AbstractValidator<SolicitarRecuperacaoSenhaCommand>
{
    /// <summary>Cria o validador.</summary>
    public SolicitarRecuperacaoSenhaValidator() =>
        RuleFor(x => x.Email).Must(e => Domain.Pacientes.Email.EhValido(e)).WithMessage("E-mail inválido.");
}

/// <summary>Envia o link quando cabível.</summary>
public sealed class SolicitarRecuperacaoSenhaHandler(IRecuperacaoSenha recuperacao) : IRequestHandler<SolicitarRecuperacaoSenhaCommand>
{
    /// <inheritdoc />
    public Task Handle(SolicitarRecuperacaoSenhaCommand r, CancellationToken ct) => recuperacao.SolicitarAsync(r.Email.Trim(), ct);
}

/// <summary>API-05: define a nova senha com o token do link.</summary>
/// <param name="UsuarioId">Conta do link.</param>
/// <param name="Token">Token do link.</param>
/// <param name="NovaSenha">Nova senha em texto, nunca registrada em log.</param>
public sealed record RedefinirSenhaCommand(Guid UsuarioId, string Token, string NovaSenha) : IRequest;

/// <summary>Valida o formato; a política de senha é aplicada pela porta.</summary>
public sealed class RedefinirSenhaValidator : AbstractValidator<RedefinirSenhaCommand>
{
    /// <summary>Cria o validador.</summary>
    public RedefinirSenhaValidator()
    {
        RuleFor(x => x.UsuarioId).NotEmpty();
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2048);
        RuleFor(x => x.NovaSenha).NotEmpty().MaximumLength(128);
    }
}

/// <summary>Redefine a senha e audita a alteração da conta.</summary>
public sealed class RedefinirSenhaHandler(IRecuperacaoSenha recuperacao, IAuditoria auditoria) : IRequestHandler<RedefinirSenhaCommand>
{
    /// <inheritdoc />
    public async Task Handle(RedefinirSenhaCommand r, CancellationToken ct)
    {
        var perfil = await recuperacao.RedefinirAsync(r.UsuarioId, r.Token, r.NovaSenha, ct);
        await auditoria.RegistrarAsync(AcaoAuditoria.Alteracao, "Conta", r.UsuarioId, perfil, r.UsuarioId, ct: ct);
    }
}
