using Clinica.Application.Common;
using Clinica.Application.Portal;
using Clinica.Domain.Pacientes;
using Clinica.Infrastructure.Persistence;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Infrastructure.Identity;

/// <summary>Contas do perfil Paciente: criação, confirmação de e-mail e vínculo com o cadastro (DT-44, RN-13 a RN-16).</summary>
public sealed class ContasPortal(UserManager<Usuario> usuarios, ClinicaDbContext db, IEmailSender email, GestaoAcesso acesso) : IContasPortal
{
    private const string MensagemLinkInvalido = "O link é inválido ou expirou. Crie a conta novamente.";

    /// <inheritdoc />
    public async Task<SolicitacaoConta> SolicitarContaAsync(string emailBruto, string senha, CancellationToken ct)
    {
        var endereco = Domain.Pacientes.Email.Criar(emailBruto).Valor;
        // Antes de consultar o e-mail: a resposta de senha fraca não pode depender de ele existir (RN-13).
        await ValidarSenhaAsync(senha, "Senha");

        var conta = await usuarios.FindByEmailAsync(endereco);
        var criadaAgora = false;
        if (conta is null)
        {
            (conta, criadaAgora) = await CriarAsync(endereco, senha);
        }

        if (conta is { EmailConfirmed: false } && await usuarios.IsInRoleAsync(conta, Perfil.Paciente))
        {
            if (!criadaAgora)
            {
                // Quem pede de novo assume a conta: a senha anterior (talvez de outra pessoa) e os links antigos deixam de valer.
                await usuarios.RemovePasswordAsync(conta);
                await usuarios.AddPasswordAsync(conta, senha);
            }

            await email.EnviarConfirmacaoAsync(endereco, conta.Id, await usuarios.GenerateEmailConfirmationTokenAsync(conta), ct);
            return new(criadaAgora ? ResultadoSolicitacaoConta.ContaCriada : ResultadoSolicitacaoConta.ConfirmacaoReenviada, conta.Id);
        }

        await email.EnviarContaExistenteAsync(endereco, ct);
        return new(ResultadoSolicitacaoConta.AvisoEnviado, conta.Id);
    }

    /// <inheritdoc />
    public async Task<ConfirmacaoEmailDto> ConfirmarEmailAsync(Guid usuarioId, string token, CancellationToken ct)
    {
        var conta = await usuarios.FindByIdAsync(usuarioId.ToString());
        if (conta is null || !await usuarios.IsInRoleAsync(conta, Perfil.Paciente)
            || !(await usuarios.ConfirmEmailAsync(conta, token)).Succeeded)
        {
            throw new RequisicaoInvalidaException("portal.link_invalido", MensagemLinkInvalido);
        }

        if (await db.Pacientes.AnyAsync(p => p.UsuarioId == conta.Id, ct))
        {
            return new(CadastroPendente: false);
        }

        var enderecoConta = conta.Email!.ToLowerInvariant();
        var paciente = await db.Pacientes.FirstOrDefaultAsync(p => p.Email == enderecoConta && p.UsuarioId == null, ct);
        if (paciente is null)
        {
            return new(CadastroPendente: true);
        }

        paciente.VincularConta(conta.Id);
        conta.Nome = $"{paciente.Nome} {paciente.Sobrenome}";
        await usuarios.UpdateAsync(conta);
        return new(CadastroPendente: false);
    }

    /// <inheritdoc />
    public async Task SincronizarContaAsync(Paciente paciente, CancellationToken ct)
    {
        if (paciente.UsuarioId is { } usuarioId)
        {
            var vinculada = await usuarios.FindByIdAsync(usuarioId.ToString());
            if (vinculada is null || string.Equals(vinculada.Email, paciente.Email, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (await usuarios.FindByEmailAsync(paciente.Email) is { } outra && outra.Id != vinculada.Id)
            {
                throw new ConflitoException("paciente.email_duplicado", "Já existe uma conta com este e-mail.");
            }

            // A recepção confirma o e-mail com o paciente, então a conta continua confirmada (PRD, riscos).
            (vinculada.Email, vinculada.UserName, vinculada.EmailConfirmed) = (paciente.Email, paciente.Email, true);
            await usuarios.UpdateAsync(vinculada);
            await acesso.RevogarSessoesAsync(vinculada.Id, ct);
            return;
        }

        var pendente = await usuarios.FindByEmailAsync(paciente.Email);
        if (pendente is { EmailConfirmed: true } && await usuarios.IsInRoleAsync(pendente, Perfil.Paciente)
            && !await db.Pacientes.AnyAsync(p => p.UsuarioId == pendente.Id, ct))
        {
            paciente.VincularConta(pendente.Id);
            pendente.Nome = $"{paciente.Nome} {paciente.Sobrenome}";
            await usuarios.UpdateAsync(pendente);
        }
    }

    private async Task<(Usuario Conta, bool CriadaAgora)> CriarAsync(string endereco, string senha)
    {
        var novo = new Usuario { UserName = endereco, Email = endereco, EmailConfirmed = false, Nome = endereco[..endereco.IndexOf('@')] };
        try
        {
            if ((await usuarios.CreateAsync(novo, senha)).Succeeded)
            {
                await usuarios.AddToRoleAsync(novo, Perfil.Paciente);
                return (novo, true);
            }
        }
        catch (DbUpdateException)
        {
            // Outra requisição criou o mesmo e-mail entre a consulta e a gravação: trata como conta existente.
            db.Entry(novo).State = EntityState.Detached;
        }

        var existente = await usuarios.FindByEmailAsync(endereco)
            ?? throw new InvalidOperationException("Não foi possível criar nem localizar a conta do portal.");
        return (existente, false);
    }

    private async Task ValidarSenhaAsync(string senha, string campo)
    {
        var erros = new List<ValidationFailure>();
        foreach (var validador in usuarios.PasswordValidators)
        {
            var resultado = await validador.ValidateAsync(usuarios, new Usuario(), senha);
            erros.AddRange(resultado.Errors.Select(e => new ValidationFailure(campo, e.Description)));
        }

        if (erros.Count > 0)
        {
            throw new ValidationException(erros);
        }
    }
}
