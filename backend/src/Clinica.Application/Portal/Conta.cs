using Clinica.Application.Common;
using Clinica.Application.Pacientes;
using Clinica.Domain.Auditoria;
using Clinica.Domain.Pacientes;
using Clinica.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Clinica.Application.Portal;

/// <summary>Mensagens do portal; iguais para qualquer e-mail, existente ou não (RN-13).</summary>
public static class MensagensPortal
{
    /// <summary>Corpo do 202 de API-06.</summary>
    public const string CadastroSolicitado =
        "Se o e-mail puder ser usado, enviamos as instruções para ele. Verifique sua caixa de entrada.";
}

/// <summary>O que a solicitação de conta fez; usado só para auditoria, nunca devolvido ao cliente (RN-13).</summary>
public enum ResultadoSolicitacaoConta
{
    /// <summary>Conta nova criada e confirmação enviada.</summary>
    ContaCriada,

    /// <summary>Conta ainda não confirmada: senha substituída e confirmação reenviada.</summary>
    ConfirmacaoReenviada,

    /// <summary>Conta já confirmada: aviso "você já possui conta" enviado.</summary>
    AvisoEnviado,
}

/// <summary>Resultado interno da solicitação de conta.</summary>
/// <param name="Resultado">O que foi feito.</param>
/// <param name="UsuarioId">Conta criada, reenviada ou já existente.</param>
public sealed record SolicitacaoConta(ResultadoSolicitacaoConta Resultado, Guid UsuarioId);

/// <summary>Resposta de API-47.</summary>
/// <param name="CadastroPendente">Verdadeiro quando a conta ainda precisa informar os dados do RF-01 (RN-16).</param>
public sealed record ConfirmacaoEmailDto(bool CadastroPendente);

/// <summary>Porta das contas do portal, implementada com Identity na infraestrutura (CMP-01).</summary>
public interface IContasPortal
{
    /// <summary>
    /// Cria a conta (ou reenvia/avisa, conforme o estado do e-mail) e envia o e-mail correspondente. Valida a senha antes
    /// de olhar o e-mail, para a resposta não depender de ele existir.
    /// </summary>
    /// <exception cref="FluentValidation.ValidationException">Senha fora da política (campo <c>Senha</c>).</exception>
    Task<SolicitacaoConta> SolicitarContaAsync(string email, string senha, CancellationToken ct);

    /// <summary>Confirma o e-mail e vincula a conta ao paciente de mesmo e-mail e sem conta (RN-14).</summary>
    /// <returns>Se o cadastro do paciente ainda está pendente.</returns>
    /// <exception cref="RequisicaoInvalidaException"><c>portal.link_invalido</c> para token inválido, vencido ou conta inexistente.</exception>
    Task<ConfirmacaoEmailDto> ConfirmarEmailAsync(Guid usuarioId, string token, CancellationToken ct);

    /// <summary>
    /// Alinha a conta ao e-mail do paciente após cadastro ou edição pela equipe: troca o e-mail de login da conta vinculada
    /// (revogando suas sessões) ou vincula a conta confirmada e pendente que usa esse e-mail (RN-14, RN-17).
    /// </summary>
    /// <exception cref="ConflitoException"><c>paciente.email_duplicado</c> quando o paciente tem conta e outra conta já usa o e-mail.</exception>
    Task SincronizarContaAsync(Paciente paciente, CancellationToken ct);
}

/// <summary>API-06: cria a conta do portal. Não é transacional: o e-mail só sai depois de a conta estar gravada.</summary>
/// <param name="Email">E-mail da conta.</param>
/// <param name="Senha">Senha em texto, nunca registrada em log.</param>
public sealed record CriarContaPortalCommand(string Email, string Senha) : IRequest;

/// <summary>Valida apenas o formato; a política de senha é aplicada pela porta, igual para qualquer e-mail.</summary>
public sealed class CriarContaPortalValidator : AbstractValidator<CriarContaPortalCommand>
{
    /// <summary>Cria o validador.</summary>
    public CriarContaPortalValidator()
    {
        RuleFor(x => x.Email).Must(e => Domain.Pacientes.Email.EhValido(e)).WithMessage("E-mail inválido.");
        RuleFor(x => x.Senha).NotEmpty().MaximumLength(128);
    }
}

/// <summary>Solicita a conta e audita a criação.</summary>
public sealed class CriarContaPortalHandler(IContasPortal contas, IAuditoria auditoria) : IRequestHandler<CriarContaPortalCommand>
{
    /// <inheritdoc />
    public async Task Handle(CriarContaPortalCommand r, CancellationToken ct)
    {
        var resultado = await contas.SolicitarContaAsync(r.Email, r.Senha, ct);
        if (resultado.Resultado == ResultadoSolicitacaoConta.ContaCriada)
        {
            await auditoria.RegistrarAsync(AcaoAuditoria.Criacao, "Conta", resultado.UsuarioId, "Paciente", resultado.UsuarioId, ct: ct);
        }
    }
}

/// <summary>API-48: autocadastro do paciente com conta ainda sem cadastro (RN-16).</summary>
public sealed record CompletarCadastroPortalCommand : DadosPaciente, ICommand<PacienteFichaDto>
{
    /// <summary>Conta que está se cadastrando; vem da sessão, nunca do corpo.</summary>
    public Guid UsuarioId { get; init; }
}

/// <summary>Valida os dados do RF-01 com as mesmas regras do cadastro pela Recepção.</summary>
public sealed class CompletarCadastroPortalValidator(RelogioClinica relogio) : DadosPacienteValidator<CompletarCadastroPortalCommand>(relogio);

/// <summary>Cria o paciente com origem Portal; CPF ou e-mail já cadastrados viram uma mensagem genérica (RF-02, RN-13, RN-16).</summary>
public sealed class CompletarCadastroPortalHandler(IPacientes pacientes, RelogioClinica relogio)
    : IRequestHandler<CompletarCadastroPortalCommand, PacienteFichaDto>
{
    /// <inheritdoc />
    public async Task<PacienteFichaDto> Handle(CompletarCadastroPortalCommand r, CancellationToken ct)
    {
        if (await pacientes.UsuarioVinculadoAsync(r.UsuarioId, ct))
        {
            throw new ConflitoException("portal.cadastro_ja_concluido", "O cadastro já foi concluído.");
        }

        if (await pacientes.BuscarPorCpfAsync(Cpf.Criar(r.Cpf).Valor, null, ct) is not null
            || await pacientes.EmailEmUsoAsync(Domain.Pacientes.Email.Criar(r.Email).Valor, null, ct))
        {
            throw new DomainException("portal.cadastro_nao_concluido", "Não foi possível concluir o cadastro. Procure a recepção da clínica.");
        }

        var paciente = PacienteMapeamento.AutoCadastro(r, r.UsuarioId, relogio.Hoje);
        pacientes.Adicionar(paciente);
        return PacienteFichaDto.De(paciente, relogio.Hoje);
    }
}

/// <summary>API-47: confirma o e-mail com o token do link.</summary>
/// <param name="UsuarioId">Conta do link.</param>
/// <param name="Token">Token do link.</param>
public sealed record ConfirmarEmailPortalCommand(Guid UsuarioId, string Token) : ICommand<ConfirmacaoEmailDto>;

/// <summary>Valida o formato.</summary>
public sealed class ConfirmarEmailPortalValidator : AbstractValidator<ConfirmarEmailPortalCommand>
{
    /// <summary>Cria o validador.</summary>
    public ConfirmarEmailPortalValidator()
    {
        RuleFor(x => x.UsuarioId).NotEmpty();
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2048);
    }
}

/// <summary>Confirma o e-mail, vincula ao paciente de mesmo e-mail e audita a alteração da conta.</summary>
public sealed class ConfirmarEmailPortalHandler(IContasPortal contas, IAuditoria auditoria)
    : IRequestHandler<ConfirmarEmailPortalCommand, ConfirmacaoEmailDto>
{
    /// <inheritdoc />
    public async Task<ConfirmacaoEmailDto> Handle(ConfirmarEmailPortalCommand r, CancellationToken ct)
    {
        var resultado = await contas.ConfirmarEmailAsync(r.UsuarioId, r.Token, ct);
        await auditoria.RegistrarAsync(AcaoAuditoria.Alteracao, "Conta", r.UsuarioId, "Paciente", r.UsuarioId, ct: ct);
        return resultado;
    }
}
