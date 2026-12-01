using System.Net;
using Clinica.Api.IntegrationTests.Infra;
using Clinica.Domain.Auditoria;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.IntegrationTests.Plataforma;

/// <summary>A API atrás do Nginx e do CloudFront honra <c>X-Forwarded-*</c> só quando habilitado (DT-41, TDD §13.5).</summary>
[TestClass]
public sealed class EncaminhamentoProxyTests
{
    private static async Task<ApiFactory> NovaFabricaAsync(bool habilitado)
    {
        var fabrica = new ApiFactory(await Ambiente.NovoBancoAsync());
        fabrica.Ajustes["Seguranca:EncaminhamentoProxy:Habilitado"] = habilitado ? "true" : "false";
        return fabrica;
    }

    private static async Task<string?> IpDoLoginAsync(ApiFactory fabrica, Navegador nav)
    {
        using var r = await nav.EntrarAsync(ApiFactory.EmailAdmin, ApiFactory.SenhaAdmin);
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await fabrica.ComoDonoAsync(db => db.Auditoria.SingleAsync(a => a.Acao == AcaoAuditoria.Login))).Ip;
    }

    [TestMethod]
    public async Task Habilitado_usa_o_cliente_dos_dois_ultimos_saltos_e_o_esquema_https()
    {
        await using var fabrica = await NovaFabricaAsync(habilitado: true);
        // Sem TratarComoHttps e com o esquema http na conexão: só o X-Forwarded-Proto faz o login funcionar.
        var nav = fabrica.NovoNavegador("http");
        nav.CabecalhosExtras["X-Forwarded-For"] = "9.9.9.9, 203.0.113.7, 198.51.100.1"; // forjado, cliente, borda
        nav.CabecalhosExtras["X-Forwarded-Proto"] = "https";

        (await IpDoLoginAsync(fabrica, nav)).ShouldBe("203.0.113.7");
    }

    [TestMethod]
    public async Task Desabilitado_ignora_os_cabecalhos_encaminhados()
    {
        await using var fabrica = await NovaFabricaAsync(habilitado: false);
        var nav = fabrica.NovoNavegador();
        nav.CabecalhosExtras["X-Forwarded-For"] = "203.0.113.7, 198.51.100.1";
        nav.CabecalhosExtras["X-Forwarded-Proto"] = "https";

        (await IpDoLoginAsync(fabrica, nav)).ShouldBe("127.0.0.1");
    }
}
