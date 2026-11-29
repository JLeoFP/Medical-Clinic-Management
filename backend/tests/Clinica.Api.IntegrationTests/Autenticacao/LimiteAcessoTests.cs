using System.Net;
using Clinica.Api.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.IntegrationTests.Autenticacao;

[TestClass]
public sealed class LimiteAcessoTests
{
    [TestMethod]
    public async Task Login_acima_do_limite_responde_429_e_nao_conta_como_falha_da_conta()
    {
        await using var fabrica = new ApiFactory(await Ambiente.NovoBancoAsync()) { LimiteAcesso = 2 };
        var nav = fabrica.NovoNavegador();
        (await nav.GetAsync("/api/v1/auth/sessao")).Dispose();

        var respostas = new List<HttpResponseMessage>();
        for (var i = 0; i < 4; i++)
        {
            respostas.Add(await nav.PostAsync("/api/v1/auth/login", new { email = ApiFactory.EmailAdmin, senha = "SenhaErrada1" }));
        }

        respostas.Take(2).ShouldAllBe(r => r.StatusCode == HttpStatusCode.Unauthorized);
        var limitada = respostas[2];
        limitada.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limitada.Headers.Contains("Retry-After").ShouldBeTrue();
        limitada.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        (await Navegador.JsonAsync(limitada)).GetProperty("code").GetString().ShouldBe("seguranca.limite_excedido");
        respostas[3].StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);

        // Só as 2 tentativas executadas contam para o bloqueio da conta.
        var falhas = await fabrica.ComoDonoAsync(db => db.Users.Where(u => u.Email == ApiFactory.EmailAdmin).Select(u => u.AccessFailedCount).SingleAsync());
        falhas.ShouldBe(2);
    }

    [TestMethod]
    public async Task Endpoint_fora_da_politica_nunca_devolve_429()
    {
        await using var fabrica = new ApiFactory(await Ambiente.NovoBancoAsync()) { LimiteAcesso = 2 };
        var nav = fabrica.NovoNavegador();

        for (var i = 0; i < 20; i++)
        {
            using var r = await nav.GetAsync("/api/v1/auth/sessao");
            r.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }
    }
}
