using System.Net;
using Clinica.Api.IntegrationTests.Cadastros;
using Clinica.Api.IntegrationTests.Infra;
using Clinica.Application.Auth;
using Clinica.Domain.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Clinica.Api.IntegrationTests.Plataforma;

/// <summary>Cabeçalhos de segurança das respostas da API, inclusive nos erros (DT-22, TDD §13.5).</summary>
[TestClass]
public sealed class CabecalhosSegurancaTests
{
    private static void ExigirCabecalhos(HttpResponseMessage r, bool noStore = true)
    {
        r.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        r.Headers.GetValues("Referrer-Policy").ShouldBe(["no-referrer"]);
        r.Headers.GetValues("X-Frame-Options").ShouldBe(["DENY"]);
        (r.Headers.CacheControl?.NoStore ?? false).ShouldBe(noStore);
    }

    [TestMethod]
    public async Task Resposta_de_sucesso_traz_os_tres_cabecalhos_e_no_store()
    {
        await using var c = await Cenario.IniciarAsync();

        using var r = await c.Admin.GetAsync("/api/v1/auth/sessao");

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        ExigirCabecalhos(r);
    }

    [TestMethod]
    public async Task Respostas_401_403_404_trazem_os_mesmos_cabecalhos()
    {
        await using var c = await Cenario.IniciarAsync();
        var recepcao = await c.EntrarComoAsync("Recepcao");

        using var r401 = await c.Fabrica.NovoNavegador().GetAsync("/api/v1/usuarios");
        using var r403 = await recepcao.GetAsync("/api/v1/usuarios");
        using var r404 = await c.Admin.GetAsync("/api/v1/nao-existe");

        (r401.StatusCode, r403.StatusCode, r404.StatusCode).ShouldBe((HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden, HttpStatusCode.NotFound));
        ExigirCabecalhos(r401);
        ExigirCabecalhos(r403);
        ExigirCabecalhos(r404);
    }

    [TestMethod]
    public async Task Resposta_422_traz_os_mesmos_cabecalhos()
    {
        var fabrica = new ApiFactory(await Ambiente.NovoBancoAsync())
        {
            Servicos = s =>
            {
                var falso = Substitute.For<IServicoAutenticacao>();
                falso.EntrarAsync(default!, default!, default).ReturnsForAnyArgs<UsuarioSessaoDto?>(_ => throw new DomainException("teste.regra", "Regra violada."));
                s.Replace(ServiceDescriptor.Scoped(_ => falso));
            },
        };
        await using var _ = fabrica;
        var nav = fabrica.NovoNavegador();
        (await nav.GetAsync("/api/v1/auth/sessao")).Dispose();

        using var r = await nav.PostAsync("/api/v1/auth/login", new { email = "a@b.com", senha = "x" });

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        ExigirCabecalhos(r);
    }

    [TestMethod]
    public async Task Fora_de_api_nao_recebe_no_store_mas_mantem_os_demais()
    {
        await using var c = await Cenario.IniciarAsync();

        using var r = await c.Admin.GetAsync("/qualquer-coisa");

        ExigirCabecalhos(r, noStore: false);
    }
}
