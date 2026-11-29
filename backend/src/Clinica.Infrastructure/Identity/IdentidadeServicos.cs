using System.Security.Claims;
using Clinica.Application.Auth;
using Clinica.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Clinica.Infrastructure.Identity;

/// <summary>Acrescenta o nome de exibição às claims do usuário.</summary>
public sealed class ClinicaClaimsPrincipalFactory(
    UserManager<Usuario> usuarios,
    RoleManager<Perfil> perfis,
    IOptions<IdentityOptions> opcoes)
    : UserClaimsPrincipalFactory<Usuario, Perfil>(usuarios, perfis, opcoes)
{
    /// <summary>Tipo da claim com o nome de exibição.</summary>
    public const string ClaimNome = "nome";

    /// <inheritdoc />
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(Usuario user)
    {
        var identidade = await base.GenerateClaimsAsync(user);
        identidade.AddClaim(new Claim(ClaimNome, user.Nome));
        return identidade;
    }
}

/// <summary>Exige letra e número na senha (DT-18); o tamanho mínimo é configurado em <see cref="IdentityOptions"/>.</summary>
public sealed class SenhaComLetraEDigitoValidator : IPasswordValidator<Usuario>
{
    /// <inheritdoc />
    public Task<IdentityResult> ValidateAsync(UserManager<Usuario> manager, Usuario user, string? password)
    {
        var senha = password ?? string.Empty;
        var erros = new List<IdentityError>();
        if (!senha.Any(char.IsLetter))
        {
            erros.Add(new IdentityError { Code = "SenhaSemLetra", Description = "A senha deve conter ao menos uma letra." });
        }

        if (!senha.Any(char.IsDigit))
        {
            erros.Add(new IdentityError { Code = "SenhaSemNumero", Description = "A senha deve conter ao menos um número." });
        }

        return Task.FromResult(erros.Count == 0 ? IdentityResult.Success : IdentityResult.Failed([.. erros]));
    }
}

/// <summary>Implementa <see cref="IServicoAutenticacao"/> sobre o Identity e o cookie de sessão.</summary>
public sealed class ServicoAutenticacao(
    UserManager<Usuario> usuarios,
    SignInManager<Usuario> entrada,
    IHttpContextAccessor http,
    ClinicaDbContext db) : IServicoAutenticacao
{
    /// <inheritdoc />
    public async Task<UsuarioSessaoDto?> EntrarAsync(string email, string senha, CancellationToken ct)
    {
        var usuario = await usuarios.FindByEmailAsync(email);
        if (usuario is null || !usuario.Ativo)
        {
            return null;
        }

        // Paciente só entra com o e-mail confirmado (DT-44); o 401 é o mesmo das credenciais inválidas (RN-13).
        if (!usuario.EmailConfirmed && await usuarios.IsInRoleAsync(usuario, Perfil.Paciente))
        {
            return null;
        }

        var resultado = await entrada.PasswordSignInAsync(usuario, senha, isPersistent: false, lockoutOnFailure: true);
        return resultado.Succeeded ? await ParaDtoAsync(usuario) : null;
    }

    /// <inheritdoc />
    public async Task SairAsync(CancellationToken ct) => await entrada.SignOutAsync();

    /// <inheritdoc />
    public async Task<UsuarioSessaoDto?> ObterSessaoAsync(CancellationToken ct)
    {
        var principal = http.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var usuario = await usuarios.GetUserAsync(principal);
        return usuario is { Ativo: true } ? await ParaDtoAsync(usuario) : null;
    }

    private async Task<UsuarioSessaoDto> ParaDtoAsync(Usuario u)
    {
        var medicoId = await db.Medicos.AsNoTracking().Where(m => m.UsuarioId == u.Id).Select(m => (Guid?)m.Id).FirstOrDefaultAsync();
        var paciente = await db.Pacientes.AsNoTracking().Where(p => p.UsuarioId == u.Id)
            .Select(p => new { p.Id, Nome = p.Nome + " " + p.Sobrenome }).FirstOrDefaultAsync();
        var perfis = await usuarios.GetRolesAsync(u);
        // Conta de paciente sem cadastro vinculado: o portal exige os dados do RF-01 (DT-44, RN-16).
        var cadastroPendente = paciente is null && perfis.Contains(Perfil.Paciente);
        // O nome do paciente vem do cadastro, que a recepção pode corrigir; antes do vínculo vale o da conta.
        return new(u.Id, paciente?.Nome ?? u.Nome, [.. perfis], paciente?.Id, medicoId, cadastroPendente, u.TrocaSenhaObrigatoria, u.Email ?? string.Empty);
    }
}

