using System.Net;
using System.Text.Json;
using Clinica.Api.IntegrationTests.Cadastros;
using Clinica.Api.IntegrationTests.Infra;
using Clinica.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.IntegrationTests.Portal;

[TestClass]
public sealed class PortalContaTests
{
    private const string Cadastro = "/api/v1/portal/cadastro";
    private const string Confirmar = "/api/v1/portal/cadastro/confirmar";
    private const string Senha = "Senha123";

    private static async Task<Navegador> AnonimoAsync(ApiFactory fabrica)
    {
        var nav = fabrica.NovoNavegador();
        (await nav.GetAsync("/api/v1/auth/sessao")).Dispose();
        return nav;
    }

    private static async Task<string> CorpoAsync(HttpResponseMessage r) => await r.Content.ReadAsStringAsync();

    private static EmailEnviado UltimaConfirmacao(ApiFactory fabrica, string email) => fabrica.Emails.De("Confirmacao", email)[^1];

    private static async Task<HttpResponseMessage> ConfirmarAsync(Navegador nav, EmailEnviado email) =>
        await nav.PostAsync(Confirmar, new { usuarioId = email.UsuarioId, token = email.Token });

    private static async Task<JsonElement> EntrarAsync(ApiFactory fabrica, string email, string senha = Senha)
    {
        var nav = fabrica.NovoNavegador();
        var r = await nav.EntrarAsync(email, senha);
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await Navegador.JsonAsync(r);
    }

    [TestMethod]
    public async Task Cadastro_de_email_novo_cria_conta_paciente_nao_confirmada_e_envia_confirmacao()
    {
        await using var c = await Cenario.IniciarAsync();
        var nav = await AnonimoAsync(c.Fabrica);

        var r = await nav.PostAsync(Cadastro, new { email = "Bruno@Exemplo.com", senha = Senha });

        r.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var conta = await c.Fabrica.ComoDonoAsync(db => db.Users.SingleAsync(u => u.Email == "bruno@exemplo.com"));
        conta.EmailConfirmed.ShouldBeFalse();
        (await c.Fabrica.ComoDonoAsync(db => (from ur in db.UserRoles join p in db.Roles on ur.RoleId equals p.Id where ur.UserId == conta.Id select p.Name).SingleAsync()))
            .ShouldBe("Paciente");
        var email = c.Fabrica.Emails.Enviados.ShouldHaveSingleItem();
        email.Tipo.ShouldBe("Confirmacao");
        email.Destinatario.ShouldBe("bruno@exemplo.com");
        email.UsuarioId.ShouldBe(conta.Id);
        email.Token.ShouldNotBeNullOrEmpty();
    }

    [TestMethod]
    public async Task Conta_confirmada_recebe_aviso_sem_criar_segunda_conta()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarUsuarioAsync("Paciente", "ana@exemplo.com");
        var nav = await AnonimoAsync(c.Fabrica);

        var r = await nav.PostAsync(Cadastro, new { email = "ana@exemplo.com", senha = "OutraSenha1" });

        r.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        c.Fabrica.Emails.Enviados.ShouldHaveSingleItem().Tipo.ShouldBe("ContaExistente");
        (await c.Fabrica.ComoDonoAsync(db => db.Users.CountAsync(u => u.Email == "ana@exemplo.com"))).ShouldBe(1);
        // A senha da conta existente não muda.
        (await EntrarAsync(c.Fabrica, "ana@exemplo.com")).GetProperty("nome").GetString().ShouldBe("Paciente");
    }

    [TestMethod]
    public async Task Conta_nao_confirmada_assume_a_ultima_senha_e_invalida_o_link_anterior()
    {
        await using var c = await Cenario.IniciarAsync();
        var nav = await AnonimoAsync(c.Fabrica);
        (await nav.PostAsync(Cadastro, new { email = "bruno@exemplo.com", senha = "SenhaDoAtacante1" })).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var primeiro = UltimaConfirmacao(c.Fabrica, "bruno@exemplo.com");

        (await nav.PostAsync(Cadastro, new { email = "bruno@exemplo.com", senha = Senha })).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var segundo = UltimaConfirmacao(c.Fabrica, "bruno@exemplo.com");

        c.Fabrica.Emails.De("Confirmacao", "bruno@exemplo.com").Count.ShouldBe(2);
        (await c.Fabrica.ComoDonoAsync(db => db.Users.CountAsync(u => u.Email == "bruno@exemplo.com"))).ShouldBe(1);
        (await ConfirmarAsync(nav, primeiro)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ConfirmarAsync(nav, segundo)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.Fabrica.NovoNavegador().EntrarAsync("bruno@exemplo.com", "SenhaDoAtacante1")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await EntrarAsync(c.Fabrica, "bruno@exemplo.com")).GetProperty("cadastroPendente").GetBoolean().ShouldBeTrue();
    }

    [TestMethod]
    public async Task Respostas_sao_identicas_para_email_novo_confirmado_e_nao_confirmado()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarUsuarioAsync("Paciente", "confirmada@exemplo.com");
        var nav = await AnonimoAsync(c.Fabrica);
        (await nav.PostAsync(Cadastro, new { email = "pendente@exemplo.com", senha = Senha })).Dispose();

        var nova = await nav.PostAsync(Cadastro, new { email = "nova@exemplo.com", senha = Senha });
        var confirmada = await nav.PostAsync(Cadastro, new { email = "confirmada@exemplo.com", senha = Senha });
        var pendente = await nav.PostAsync(Cadastro, new { email = "pendente@exemplo.com", senha = Senha });

        new[] { nova, confirmada, pendente }.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Accepted);
        var corpoNova = await CorpoAsync(nova);
        corpoNova.ShouldNotBeNullOrEmpty();
        (await CorpoAsync(confirmada)).ShouldBe(corpoNova);
        (await CorpoAsync(pendente)).ShouldBe(corpoNova);
    }

    [TestMethod]
    public async Task Senha_fraca_responde_400_igual_para_email_novo_e_existente()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarUsuarioAsync("Paciente", "ana@exemplo.com");
        var nav = await AnonimoAsync(c.Fabrica);

        var nova = await nav.PostAsync(Cadastro, new { email = "nova@exemplo.com", senha = "curta" });
        var existente = await nav.PostAsync(Cadastro, new { email = "ana@exemplo.com", senha = "curta" });
        var semNumero = await nav.PostAsync(Cadastro, new { email = "nova@exemplo.com", senha = "somenteletras" });

        nova.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        existente.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        semNumero.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var erros = (await Navegador.JsonAsync(nova)).GetProperty("errors");
        erros.TryGetProperty("senha", out _).ShouldBeTrue();
        // Mesmo corpo (exceto traceId) para e-mail novo e existente.
        static string SemTrace(string json) => System.Text.RegularExpressions.Regex.Replace(json, "\"traceId\":\"[^\"]*\"", string.Empty);
        SemTrace(await CorpoAsync(existente)).ShouldBe(SemTrace(await CorpoAsync(nova)));
        (await c.Fabrica.ComoDonoAsync(db => db.Users.CountAsync(u => u.Email == "nova@exemplo.com"))).ShouldBe(0);
        c.Fabrica.Emails.Enviados.ShouldBeEmpty();
    }

    [TestMethod]
    public async Task Confirmacao_vincula_a_conta_ao_paciente_de_mesmo_email()
    {
        await using var c = await Cenario.IniciarAsync();
        var criado = await c.Admin.PostAsync("/api/v1/pacientes", Dados.Paciente(Dados.Cpf(123456789), "ana@exemplo.com"));
        criado.StatusCode.ShouldBe(HttpStatusCode.Created);
        var pacienteId = (await Navegador.JsonAsync(criado)).GetProperty("id").GetGuid();
        var nav = await AnonimoAsync(c.Fabrica);
        (await nav.PostAsync(Cadastro, new { email = "ana@exemplo.com", senha = Senha })).Dispose();

        var r = await ConfirmarAsync(nav, UltimaConfirmacao(c.Fabrica, "ana@exemplo.com"));

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Navegador.JsonAsync(r)).GetProperty("cadastroPendente").GetBoolean().ShouldBeFalse();
        var paciente = await c.Fabrica.ComoDonoAsync(db => db.Pacientes.SingleAsync());
        paciente.UsuarioId.ShouldNotBeNull();
        var sessao = await EntrarAsync(c.Fabrica, "ana@exemplo.com");
        sessao.GetProperty("pacienteId").GetGuid().ShouldBe(pacienteId);
        sessao.GetProperty("cadastroPendente").GetBoolean().ShouldBeFalse();
        sessao.GetProperty("nome").GetString().ShouldBe("Ana Souza");
        sessao.GetProperty("email").GetString().ShouldBe("ana@exemplo.com");
        sessao.GetProperty("perfis")[0].GetString().ShouldBe("Paciente");
    }

    [TestMethod]
    public async Task Confirmacao_sem_cadastro_previo_deixa_o_cadastro_pendente_sem_criar_paciente()
    {
        await using var c = await Cenario.IniciarAsync();
        var nav = await AnonimoAsync(c.Fabrica);
        (await nav.PostAsync(Cadastro, new { email = "bruno@exemplo.com", senha = Senha })).Dispose();

        var r = await ConfirmarAsync(nav, UltimaConfirmacao(c.Fabrica, "bruno@exemplo.com"));

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Navegador.JsonAsync(r)).GetProperty("cadastroPendente").GetBoolean().ShouldBeTrue();
        (await c.Fabrica.ComoDonoAsync(db => db.Pacientes.CountAsync())).ShouldBe(0);
        var sessao = await EntrarAsync(c.Fabrica, "bruno@exemplo.com");
        sessao.GetProperty("pacienteId").ValueKind.ShouldBe(JsonValueKind.Null);
        sessao.GetProperty("cadastroPendente").GetBoolean().ShouldBeTrue();
    }

    [TestMethod]
    public async Task Link_invalido_ou_conta_inexistente_respondem_400_e_nao_confirmam()
    {
        await using var c = await Cenario.IniciarAsync();
        var nav = await AnonimoAsync(c.Fabrica);
        (await nav.PostAsync(Cadastro, new { email = "bruno@exemplo.com", senha = Senha })).Dispose();
        var link = UltimaConfirmacao(c.Fabrica, "bruno@exemplo.com");

        var tokenErrado = await nav.PostAsync(Confirmar, new { usuarioId = link.UsuarioId, token = "token-invalido" });
        var contaInexistente = await nav.PostAsync(Confirmar, new { usuarioId = Guid.CreateVersion7(), token = link.Token });

        foreach (var r in new[] { tokenErrado, contaInexistente })
        {
            r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await Navegador.JsonAsync(r)).GetProperty("code").GetString().ShouldBe("portal.link_invalido");
        }

        (await c.Fabrica.ComoDonoAsync(db => db.Users.SingleAsync(u => u.Email == "bruno@exemplo.com"))).EmailConfirmed.ShouldBeFalse();
    }

    [TestMethod]
    public async Task Link_de_confirmacao_vencido_responde_400()
    {
        await using var fabrica = new ApiFactory(await Ambiente.NovoBancoAsync())
        {
            // O Identity mede a validade com o relógio do sistema; encurta a janela em vez de avançar o relógio falso.
            Servicos = s => s.Configure<ConfirmacaoEmailTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromSeconds(1)),
        };
        var nav = await AnonimoAsync(fabrica);
        (await nav.PostAsync(Cadastro, new { email = "bruno@exemplo.com", senha = Senha })).Dispose();
        var link = UltimaConfirmacao(fabrica, "bruno@exemplo.com");

        await Task.Delay(TimeSpan.FromSeconds(2));
        var r = await ConfirmarAsync(nav, link);

        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(r)).GetProperty("code").GetString().ShouldBe("portal.link_invalido");
    }

    [TestMethod]
    public async Task Login_de_paciente_sem_email_confirmado_devolve_o_mesmo_401_de_credenciais_invalidas()
    {
        await using var c = await Cenario.IniciarAsync();
        var nav = await AnonimoAsync(c.Fabrica);
        (await nav.PostAsync(Cadastro, new { email = "bruno@exemplo.com", senha = Senha })).Dispose();

        var naoConfirmada = await c.Fabrica.NovoNavegador().EntrarAsync("bruno@exemplo.com", Senha);
        var senhaErrada = await c.Fabrica.NovoNavegador().EntrarAsync(ApiFactory.EmailAdmin, "SenhaErrada1");

        naoConfirmada.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var a = await Navegador.JsonAsync(naoConfirmada);
        var b = await Navegador.JsonAsync(senhaErrada);
        a.GetProperty("code").GetString().ShouldBe(b.GetProperty("code").GetString());
        a.GetProperty("detail").GetString().ShouldBe(b.GetProperty("detail").GetString());
    }
}
