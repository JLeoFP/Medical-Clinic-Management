using Clinica.Application.Common;
using Clinica.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Clinica.Application.Usuarios;

/// <summary>Perfis que a gestão de usuários internos aceita (o Paciente nasce no portal).</summary>
public static class PerfisInternos
{
    /// <summary>Nomes dos perfis internos.</summary>
    public static readonly IReadOnlyList<string> Todos = ["Administrador", "Medico", "Recepcao"];
}

/// <summary>Usuário interno (API-07 a API-09).</summary>
/// <param name="Id">Identificador.</param>
/// <param name="Nome">Nome de exibição.</param>
/// <param name="Email">E-mail de acesso.</param>
/// <param name="Perfil">Perfil único do usuário.</param>
/// <param name="Ativo">Situação.</param>
public sealed record UsuarioDto(Guid Id, string Nome, string Email, string Perfil, bool Ativo);

/// <summary>Porta de gestão de contas internas, implementada com Identity na infraestrutura.</summary>
public interface IGestaoAcesso
{
    /// <summary>Lista usuários internos (sem Paciente), ordenados por nome.</summary>
    Task<PaginaDto<UsuarioDto>> ListarAsync(string? perfil, bool? ativo, int pagina, int tamanho, CancellationToken ct);

    /// <summary>Cria o usuário; lança <see cref="ConflitoException"/> (e-mail) ou <see cref="ValidationException"/> (senha).</summary>
    Task<UsuarioDto> CriarAsync(string nome, string email, string perfil, string senha, CancellationToken ct);

    /// <summary>Edita nome, e-mail e perfil; lança <see cref="NaoEncontradoException"/> ou <see cref="ConflitoException"/>.</summary>
    Task<UsuarioDto> EditarAsync(Guid id, string nome, string email, string perfil, CancellationToken ct);

    /// <summary>Desativa o usuário interno e revoga suas sessões; <c>false</c> se não existe ou não é interno.</summary>
    Task<bool> DesativarAsync(Guid usuarioId, CancellationToken ct = default);

    /// <summary>Indica se o usuário existe, está ativo e possui o perfil.</summary>
    Task<bool> PossuiPerfilAsync(Guid usuarioId, string perfil, CancellationToken ct);
}

/// <summary>API-07: lista usuários internos.</summary>
public sealed record ListarUsuariosQuery(string? Perfil, bool? Ativo, int Page = 1, int PageSize = 20)
    : IQuery<PaginaDto<UsuarioDto>>;

/// <summary>Valida paginação e filtro de perfil.</summary>
public sealed class ListarUsuariosValidator : AbstractValidator<ListarUsuariosQuery>
{
    /// <summary>Cria o validador.</summary>
    public ListarUsuariosValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Perfil).Must(p => p is null || PerfisInternos.Todos.Contains(p)).WithMessage("Perfil inválido.");
    }
}

/// <summary>Executa a listagem.</summary>
public sealed class ListarUsuariosHandler(IGestaoAcesso acesso) : IRequestHandler<ListarUsuariosQuery, PaginaDto<UsuarioDto>>
{
    /// <inheritdoc />
    public Task<PaginaDto<UsuarioDto>> Handle(ListarUsuariosQuery r, CancellationToken ct) =>
        acesso.ListarAsync(r.Perfil, r.Ativo, r.Page, r.PageSize, ct);
}

/// <summary>API-08: cria usuário interno.</summary>
/// <param name="Nome">Nome de exibição.</param>
/// <param name="Email">E-mail único.</param>
/// <param name="Perfil">Administrador, Medico ou Recepcao.</param>
/// <param name="Senha">Senha inicial, nunca registrada em log.</param>
public sealed record CriarUsuarioCommand(string Nome, string Email, string Perfil, string Senha) : ICommand<UsuarioDto>;

/// <summary>Valida a criação.</summary>
public sealed class CriarUsuarioValidator : AbstractValidator<CriarUsuarioCommand>
{
    /// <summary>Cria o validador.</summary>
    public CriarUsuarioValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().MaximumLength(254).EmailAddress();
        RuleFor(x => x.Perfil).Must(p => PerfisInternos.Todos.Contains(p)).WithMessage("Perfil inválido.");
        RuleFor(x => x.Senha).NotEmpty().MaximumLength(128);
    }
}

/// <summary>Executa a criação.</summary>
public sealed class CriarUsuarioHandler(IGestaoAcesso acesso) : IRequestHandler<CriarUsuarioCommand, UsuarioDto>
{
    /// <inheritdoc />
    public Task<UsuarioDto> Handle(CriarUsuarioCommand r, CancellationToken ct) =>
        acesso.CriarAsync(r.Nome.Trim(), r.Email.Trim(), r.Perfil, r.Senha, ct);
}

/// <summary>API-09: edita usuário interno.</summary>
/// <param name="Id">Usuário editado.</param>
/// <param name="Nome">Nome de exibição.</param>
/// <param name="Email">E-mail único.</param>
/// <param name="Perfil">Administrador, Medico ou Recepcao.</param>
public sealed record EditarUsuarioCommand(Guid Id, string Nome, string Email, string Perfil) : ICommand<UsuarioDto>;

/// <summary>Valida a edição.</summary>
public sealed class EditarUsuarioValidator : AbstractValidator<EditarUsuarioCommand>
{
    /// <summary>Cria o validador.</summary>
    public EditarUsuarioValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().MaximumLength(254).EmailAddress();
        RuleFor(x => x.Perfil).Must(p => PerfisInternos.Todos.Contains(p)).WithMessage("Perfil inválido.");
    }
}

/// <summary>Executa a edição.</summary>
public sealed class EditarUsuarioHandler(IGestaoAcesso acesso) : IRequestHandler<EditarUsuarioCommand, UsuarioDto>
{
    /// <inheritdoc />
    public Task<UsuarioDto> Handle(EditarUsuarioCommand r, CancellationToken ct) =>
        acesso.EditarAsync(r.Id, r.Nome.Trim(), r.Email.Trim(), r.Perfil, ct);
}

/// <summary>API-10: desativa usuário e revoga suas sessões.</summary>
/// <param name="Id">Usuário desativado.</param>
public sealed record DesativarUsuarioCommand(Guid Id) : ICommand<bool>;

/// <summary>Impede a autodesativação e delega à porta (DT-48).</summary>
public sealed class DesativarUsuarioHandler(IGestaoAcesso acesso, IUsuarioAtual atual) : IRequestHandler<DesativarUsuarioCommand, bool>
{
    /// <inheritdoc />
    public async Task<bool> Handle(DesativarUsuarioCommand r, CancellationToken ct)
    {
        if (atual.Id == r.Id)
        {
            throw new DomainException("usuario.autodesativacao", "Você não pode desativar a própria conta.");
        }

        return await acesso.DesativarAsync(r.Id, ct)
            ? true
            : throw new NaoEncontradoException("Usuário não encontrado.");
    }
}
