using Clinica.Api.IntegrationTests.Infra;
using Clinica.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Clinica.Api.IntegrationTests.Autenticacao;

[TestClass]
public sealed class TokensContaTests
{
    [TestMethod]
    public async Task Redefinicao_vale_1_hora_e_confirmacao_24_horas_com_provedores_distintos()
    {
        await using var fabrica = new ApiFactory(await Ambiente.NovoBancoAsync());
        await using var escopo = fabrica.Services.CreateAsyncScope();
        var sp = escopo.ServiceProvider;

        sp.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value.TokenLifespan.ShouldBe(TimeSpan.FromHours(1));
        sp.GetRequiredService<IOptions<ConfirmacaoEmailTokenProviderOptions>>().Value.TokenLifespan.ShouldBe(TimeSpan.FromHours(24));

        var identidade = sp.GetRequiredService<IOptions<IdentityOptions>>().Value.Tokens;
        identidade.EmailConfirmationTokenProvider.ShouldBe(ConfirmacaoEmailTokenProviderOptions.NomeProvedor);
        identidade.PasswordResetTokenProvider.ShouldBe(TokenOptions.DefaultProvider);
    }
}
