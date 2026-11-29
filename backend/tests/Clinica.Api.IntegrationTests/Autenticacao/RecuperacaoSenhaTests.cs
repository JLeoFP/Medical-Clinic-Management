using System.Net;
using Clinica.Api.IntegrationTests.Cadastros;
using Clinica.Api.IntegrationTests.Infra;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Clinica.Api.IntegrationTests.Autenticacao;

[TestClass]
public sealed class RecuperacaoSenhaTests
{
    private const string Esqueci = "/api/v1/auth/esqueci-senha";
    private const string Redefinir = "/api/v1/auth/redefinir-senha";
    private const string NovaSenha = "NovaSenha456";

    private static async Task<Navegador> AnonimoAsync(ApiFactory fabrica)
    {
        var nav = fabrica.NovoNavegador();
        (await nav.GetAsync("/api/v1/auth/sessao")).Dispose();
        return nav;
    }

    private static async Task<EmailEnviado> SolicitarAsync(ApiFactory fabrica, Navegador nav, string email)
    {
        (await nav.PostAsync(Esqueci, new { email })).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        return fabrica.Emails.De("Redefinicao", email)[^1];
    }

    private static Task<HttpResponseMessage> RedefinirAsync(Navegador nav, EmailEnviado link, string senha = NovaSenha) =>
        nav.PostAsync(Redefinir, new { usuarioId = link.UsuarioId, token = link.Token, novaSenha = senha });

    [TestMethod]
    public async Task Email_de_conta_ativa_recebe_o_link_e_a_nova_senha_substitui_a_antiga()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarUsuarioAsync("Paciente", "ana@exemplo.com");
        var nav = await AnonimoAsync(c.Fabrica);

        var link = await SolicitarAsync(c.Fabrica, nav, "Ana@Exemplo.com");
        var r = await RedefinirAsync(nav, link);

        r.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await c.Fabrica.NovoNavegador().EntrarAsync("ana@exemplo.com", Cenario.Senha)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await c.Fabrica.NovoNavegador().EntrarAsync("ana@exemplo.com", NovaSenha)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task Email_inexistente_desativado_ou_nao_confirmado_recebe_o_mesmo_202_sem_envio()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarUsuarioAsync("Paciente", "desativada@exemplo.com");
        await c.Fabrica.ComoDonoAsync(db => db.Users.Where(u => u.Email == "desativada@exemplo.com").ExecuteUpdateAsync(s => s.SetProperty(u => u.Ativo, false)));
        var nav = await AnonimoAsync(c.Fabrica);
        (await nav.PostAsync("/api/v1/portal/cadastro", new { email = "pendente@exemplo.com", senha = Cenario.Senha })).Dispose();
        var enviadosAntes = c.Fabrica.Emails.Enviados.Count;

        var respostas = new List<string>();
        foreach (var email in new[] { "naoexiste@exemplo.com", "desativada@exemplo.com", "pendente@exemplo.com" })
        {
            var r = await nav.PostAsync(Esqueci, new { email });
            r.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            respostas.Add(await r.Content.ReadAsStringAsync());
        }

        respostas.Distinct().Count().ShouldBe(1);
        c.Fabrica.Emails.Enviados.Count.ShouldBe(enviadosAntes);
        c.Fabrica.Emails.Enviados.ShouldNotContain(e => e.Tipo == "Redefinicao");
    }

    [TestMethod]
    public async Task Resposta_e_igual_para_conta_existente_e_inexistente()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarUsuarioAsync("Paciente", "ana@exemplo.com");
        var nav = await AnonimoAsync(c.Fabrica);

        var existente = await nav.PostAsync(Esqueci, new { email = "ana@exemplo.com" });
        var inexistente = await nav.PostAsync(Esqueci, new { email = "ninguem@exemplo.com" });

        (await existente.Content.ReadAsStringAsync()).ShouldBe(await inexistente.Content.ReadAsStringAsync());
    }

    [TestMethod]
    public async Task Link_reutilizado_responde_400_auth_link_invalido()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarUsuarioAsync("Paciente", "ana@exemplo.com");
        var nav = await AnonimoAsync(c.Fabrica);
        var link = await SolicitarAsync(c.Fabrica, nav, "ana@exemplo.com");
        (await RedefinirAsync(nav, link)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var segunda = await RedefinirAsync(nav, link, "OutraSenha789");

        segunda.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(segunda)).GetProperty("code").GetString().ShouldBe("auth.link_invalido");
        (await c.Fabrica.NovoNavegador().EntrarAsync("ana@exemplo.com", NovaSenha)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task Link_vencido_responde_400()
    {
        await using var fabrica = new ApiFactory(await Ambiente.NovoBancoAsync())
        {
            // O Identity mede a validade com o relógio do sistema; encurta a janela em vez de avançar o relógio falso.
            Servicos = s => s.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromSeconds(1)),
        };
        var admin = fabrica.NovoNavegador();
        (await admin.EntrarAsync(ApiFactory.EmailAdmin, ApiFactory.SenhaAdmin)).EnsureSuccessStatusCode();
        var nav = await AnonimoAsync(fabrica);
        var link = await SolicitarAsync(fabrica, nav, ApiFactory.EmailAdmin);

        await Task.Delay(TimeSpan.FromSeconds(2));
        var r = await RedefinirAsync(nav, link);

        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(r)).GetProperty("code").GetString().ShouldBe("auth.link_invalido");
    }

    [TestMethod]
    public async Task Redefinicao_revoga_sessoes_abertas_e_encerra_o_bloqueio()
    {
        await using var c = await Cenario.IniciarAsync();
        var recepcao = await c.EntrarComoAsync("Recepcao");
        (await recepcao.GetAsync("/api/v1/pacientes")).StatusCode.ShouldBe(HttpStatusCode.OK);
        for (var i = 0; i < 5; i++)
        {
            (await c.Fabrica.NovoNavegador().EntrarAsync("recepcao@clinica.test", "SenhaErrada1")).Dispose();
        }

        (await c.Fabrica.NovoNavegador().EntrarAsync("recepcao@clinica.test", Cenario.Senha)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized); // bloqueada
        var nav = await AnonimoAsync(c.Fabrica);
        var link = await SolicitarAsync(c.Fabrica, nav, "recepcao@clinica.test");

        (await RedefinirAsync(nav, link)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await recepcao.GetAsync("/api/v1/pacientes")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await c.Fabrica.NovoNavegador().EntrarAsync("recepcao@clinica.test", NovaSenha)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task Senha_fraca_responde_400_no_campo_e_o_link_continua_valido()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarUsuarioAsync("Paciente", "ana@exemplo.com");
        var nav = await AnonimoAsync(c.Fabrica);
        var link = await SolicitarAsync(c.Fabrica, nav, "ana@exemplo.com");

        var fraca = await RedefinirAsync(nav, link, "curta");

        fraca.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(fraca)).GetProperty("errors").TryGetProperty("novaSenha", out _).ShouldBeTrue();
        (await RedefinirAsync(nav, link)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TestMethod]
    public async Task Token_de_outra_conta_nao_redefine_a_senha()
    {
        await using var c = await Cenario.IniciarAsync();
        var ana = await c.CriarUsuarioAsync("Paciente", "ana@exemplo.com");
        await c.CriarUsuarioAsync("Paciente", "bruno@exemplo.com");
        var nav = await AnonimoAsync(c.Fabrica);
        var linkBruno = await SolicitarAsync(c.Fabrica, nav, "bruno@exemplo.com");

        var r = await nav.PostAsync(Redefinir, new { usuarioId = ana, token = linkBruno.Token, novaSenha = NovaSenha });

        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await c.Fabrica.NovoNavegador().EntrarAsync("ana@exemplo.com", Cenario.Senha)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
