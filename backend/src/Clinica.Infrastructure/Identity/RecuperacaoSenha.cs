using Clinica.Application.Auth;
using Clinica.Application.Common;
using Microsoft.AspNetCore.Identity;

namespace Clinica.Infrastructure.Identity;

/// <summary>Recuperação de senha por link de 1 h e uso único (RF-24, RN-13, RN-15, DT-44).</summary>
public sealed class RecuperacaoSenha(UserManager<Usuario> usuarios, GestaoAcesso acesso, IEmailSender email) : IRecuperacaoSenha
{
    /// <inheritdoc />
    public async Task SolicitarAsync(string endereco, CancellationToken ct)
    {
        // Conta não confirmada segue pelo link de confirmação; inativa e inexistente ficam em silêncio (RN-13).
        if (await usuarios.FindByEmailAsync(endereco) is { Ativo: true, EmailConfirmed: true } conta)
        {
            await email.EnviarRedefinicaoAsync(conta.Email!, conta.Id, await usuarios.GeneratePasswordResetTokenAsync(conta), ct);
        }
    }

    /// <inheritdoc />
    public async Task<string?> RedefinirAsync(Guid usuarioId, string token, string novaSenha, CancellationToken ct)
    {
        // Antes do token: senha fraca não consome o link.
        await PoliticaSenha.ValidarAsync(usuarios, novaSenha, "NovaSenha");

        var conta = await usuarios.FindByIdAsync(usuarioId.ToString());
        if (conta is not { Ativo: true } || !(await usuarios.ResetPasswordAsync(conta, token, novaSenha)).Succeeded)
        {
            throw new RequisicaoInvalidaException("auth.link_invalido", MensagensRecuperacao.LinkInvalido);
        }

        // A nova senha é escolhida pelo dono da conta: encerra bloqueio, troca obrigatória e sessões abertas (DT-45).
        conta.TrocaSenhaObrigatoria = false;
        await usuarios.UpdateAsync(conta);
        await usuarios.SetLockoutEndDateAsync(conta, null);
        await usuarios.ResetAccessFailedCountAsync(conta);
        await acesso.RevogarSessoesAsync(conta.Id, ct);
        return (await usuarios.GetRolesAsync(conta)).FirstOrDefault();
    }
}
