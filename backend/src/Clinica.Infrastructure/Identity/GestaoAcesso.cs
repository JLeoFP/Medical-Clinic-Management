using Clinica.Application.Common;
using Clinica.Application.Usuarios;
using Clinica.Infrastructure.Persistence;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Infrastructure.Identity;

/// <summary>Gestão de contas internas e operações que invalidam sessões (desativar usuário, trocar senha) — RNF-02, DT-45.</summary>
public sealed class GestaoAcesso(UserManager<Usuario> usuarios, ClinicaDbContext db, TimeProvider relogio) : IGestaoAcesso
{
    /// <inheritdoc />
    public async Task<PaginaDto<UsuarioDto>> ListarAsync(string? perfil, bool? ativo, int pagina, int tamanho, CancellationToken ct)
    {
        var consulta = from u in db.Users
                       join ur in db.UserRoles on u.Id equals ur.UserId
                       join r in db.Roles on ur.RoleId equals r.Id
                       where r.Name != Perfil.Paciente && (perfil == null || r.Name == perfil) && (ativo == null || u.Ativo == ativo)
                       orderby u.Nome, u.Id
                       select new UsuarioDto(u.Id, u.Nome, u.Email!, r.Name!, u.Ativo);
        var total = await consulta.CountAsync(ct);
        var itens = await consulta.Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync(ct);
        return new PaginaDto<UsuarioDto>(itens, pagina, tamanho, total);
    }

    /// <inheritdoc />
    public async Task<UsuarioDto> CriarAsync(string nome, string email, string perfil, string senha, CancellationToken ct)
    {
        if (await usuarios.FindByEmailAsync(email) is not null)
        {
            throw EmailDuplicado();
        }

        var usuario = new Usuario { UserName = email, Email = email, EmailConfirmed = true, Nome = nome };
        var criado = await usuarios.CreateAsync(usuario, senha);
        if (!criado.Succeeded)
        {
            // Descrições do Identity não repetem a senha nem o e-mail.
            throw new ValidationException(criado.Errors.Select(e => new ValidationFailure("Senha", e.Description)));
        }

        await usuarios.AddToRoleAsync(usuario, perfil);
        return new UsuarioDto(usuario.Id, usuario.Nome, email, perfil, usuario.Ativo);
    }

    /// <inheritdoc />
    public async Task<UsuarioDto> EditarAsync(Guid id, string nome, string email, string perfil, CancellationToken ct)
    {
        var usuario = await ObterInternoAsync(id) ?? throw new NaoEncontradoException("Usuário não encontrado.");
        var outro = await usuarios.FindByEmailAsync(email);
        if (outro is not null && outro.Id != id)
        {
            throw EmailDuplicado();
        }

        (usuario.Nome, usuario.Email, usuario.UserName) = (nome, email, email);
        var atualizado = await usuarios.UpdateAsync(usuario);
        if (!atualizado.Succeeded)
        {
            throw new ValidationException(atualizado.Errors.Select(e => new ValidationFailure("Email", e.Description)));
        }

        var atuais = await usuarios.GetRolesAsync(usuario);
        if (!atuais.SequenceEqual([perfil]))
        {
            await usuarios.RemoveFromRolesAsync(usuario, atuais);
            await usuarios.AddToRoleAsync(usuario, perfil);
            // As claims de perfil ficam no ticket da sessão: força novo login com o perfil novo.
            await RevogarSessoesAsync(id, ct);
        }

        return new UsuarioDto(usuario.Id, usuario.Nome, email, perfil, usuario.Ativo);
    }

    /// <summary>Desativa o usuário interno e revoga todas as suas sessões.</summary>
    /// <returns><c>false</c> se o usuário não existe ou é um paciente.</returns>
    public async Task<bool> DesativarAsync(Guid usuarioId, CancellationToken ct = default)
    {
        var usuario = await ObterInternoAsync(usuarioId);
        if (usuario is null)
        {
            return false;
        }

        usuario.Ativo = false;
        await usuarios.UpdateAsync(usuario);
        await RevogarSessoesAsync(usuarioId, ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<bool> PossuiPerfilAsync(Guid usuarioId, string perfil, CancellationToken ct) =>
        await usuarios.FindByIdAsync(usuarioId.ToString()) is { Ativo: true } u && await usuarios.IsInRoleAsync(u, perfil);

    /// <summary>Troca a senha (validando a política) e revoga todas as sessões.</summary>
    public async Task<IdentityResult> TrocarSenhaAsync(Guid usuarioId, string senhaAtual, string novaSenha, CancellationToken ct = default)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString())
            ?? throw new InvalidOperationException("Usuário não encontrado.");
        var resultado = await usuarios.ChangePasswordAsync(usuario, senhaAtual, novaSenha);
        if (resultado.Succeeded)
        {
            usuario.TrocaSenhaObrigatoria = false;
            await usuarios.UpdateAsync(usuario);
            await RevogarSessoesAsync(usuarioId, ct);
        }

        return resultado;
    }

    private static ConflitoException EmailDuplicado() => new("usuario.email_duplicado", "E-mail já usado por outra conta.");

    private async Task<Usuario?> ObterInternoAsync(Guid id)
    {
        var usuario = await usuarios.FindByIdAsync(id.ToString());
        return usuario is not null && !await usuarios.IsInRoleAsync(usuario, Perfil.Paciente) ? usuario : null;
    }

    /// <summary>Revoga todas as sessões abertas do usuário.</summary>
    public Task<int> RevogarSessoesAsync(Guid usuarioId, CancellationToken ct) =>
        db.Sessoes.Where(s => s.UsuarioId == usuarioId && s.RevogadaEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevogadaEm, relogio.GetUtcNow()), ct);
}
