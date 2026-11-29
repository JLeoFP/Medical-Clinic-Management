using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;

namespace Clinica.Infrastructure.Identity;

/// <summary>Aplica a política de senha do Identity sem depender de existir um usuário (a resposta não pode revelar e-mails — RN-13).</summary>
internal static class PoliticaSenha
{
    /// <summary>Valida a senha com todos os validadores registrados.</summary>
    /// <param name="usuarios">Gerenciador de usuários, de onde vêm os validadores.</param>
    /// <param name="senha">Senha candidata.</param>
    /// <param name="campo">Nome do campo no erro de validação (vira a chave em <c>errors</c>).</param>
    /// <exception cref="ValidationException">A senha viola a política.</exception>
    internal static async Task ValidarAsync(UserManager<Usuario> usuarios, string senha, string campo)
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
