using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clinica.Infrastructure.Identity;

/// <summary>Opções do provedor do token de confirmação de e-mail, com validade própria de 24 h (DT-44).</summary>
public sealed class ConfirmacaoEmailTokenProviderOptions : DataProtectionTokenProviderOptions
{
    /// <summary>Nome do provedor registrado em <see cref="TokenOptions.EmailConfirmationTokenProvider"/>.</summary>
    public const string NomeProvedor = "ConfirmacaoEmail";

    /// <summary>Validade do link de confirmação.</summary>
    public static readonly TimeSpan Validade = TimeSpan.FromHours(24);

    /// <summary>Validade do link de redefinição de senha (RN-15).</summary>
    public static readonly TimeSpan ValidadeRedefinicao = TimeSpan.FromHours(1);

    /// <summary>Cria as opções com nome e validade da confirmação.</summary>
    public ConfirmacaoEmailTokenProviderOptions()
    {
        Name = NomeProvedor;
        TokenLifespan = Validade;
    }
}

/// <summary>Provedor de token de confirmação de e-mail, separado do de redefinição (1 h) para ter validade de 24 h.</summary>
public sealed class ConfirmacaoEmailTokenProvider(
    IDataProtectionProvider protecao,
    IOptions<ConfirmacaoEmailTokenProviderOptions> opcoes,
    ILogger<DataProtectorTokenProvider<Usuario>> log)
    : DataProtectorTokenProvider<Usuario>(protecao, opcoes, log);
