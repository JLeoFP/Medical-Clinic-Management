using System.Net;
using System.Text.Json;
using Clinica.Api.IntegrationTests.Cadastros;
using Clinica.Api.IntegrationTests.Infra;
using Clinica.Domain.Pacientes;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.IntegrationTests.Portal;

[TestClass]
public sealed class PortalCadastroTests
{
    private const string MeuCadastro = "/api/v1/portal/cadastro";
    private const string Completar = "/api/v1/portal/meu-cadastro";
    private const string Senha = "Senha123";

    /// <summary>Cria a conta pelo portal, confirma o e-mail pelo link "enviado" e entra; devolve o navegador autenticado.</summary>
    private static async Task<Navegador> EntrarComContaAsync(Cenario c, string email)
    {
        var nav = c.Fabrica.NovoNavegador();
        (await nav.GetAsync("/api/v1/auth/sessao")).Dispose();
        (await nav.PostAsync(MeuCadastro, new { email, senha = Senha })).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var link = c.Fabrica.Emails.De("Confirmacao", email)[^1];
        (await nav.PostAsync("/api/v1/portal/cadastro/confirmar", new { usuarioId = link.UsuarioId, token = link.Token })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await nav.EntrarAsync(email, Senha)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return nav;
    }

    private static async Task<JsonElement> CadastrarPacienteAsync(Cenario c, int semente, string email, string nome = "Ana")
    {
        var r = await c.Admin.PostAsync("/api/v1/pacientes", Dados.Paciente(Dados.Cpf(semente), email, nome));
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await Navegador.JsonAsync(r);
    }

    private static async Task<JsonElement> SessaoAsync(Navegador nav) => await Navegador.JsonAsync(await nav.GetAsync("/api/v1/auth/sessao"));

    private static async Task<HttpResponseMessage> TrocarEmailAsync(Cenario c, JsonElement ficha, int semente, string novoEmail)
    {
        // A versão devolvida no cadastro é anterior à gravação: relê a ficha, como o contrato exige.
        var url = $"/api/v1/pacientes/{ficha.GetProperty("id").GetGuid()}";
        var atual = await Navegador.JsonAsync(await c.Admin.GetAsync(url));
        return await c.Admin.EnviarAsync(HttpMethod.Put, url, Dados.Paciente(Dados.Cpf(semente), novoEmail, versao: atual.GetProperty("versao").GetUInt32()));
    }

    [TestMethod]
    public async Task Autocadastro_cria_paciente_origem_portal_com_o_email_da_conta()
    {
        await using var c = await Cenario.IniciarAsync();
        var bruno = await EntrarComContaAsync(c, "bruno@exemplo.com");

        // O e-mail enviado no corpo é ignorado: vale o da conta.
        var r = await bruno.PostAsync(Completar, Dados.Paciente(Dados.Cpf(111222333), "outro@exemplo.com", "Bruno", "Lima"));

        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        var criado = await Navegador.JsonAsync(r);
        var paciente = await c.Fabrica.ComoDonoAsync(db => db.Pacientes.SingleAsync());
        paciente.Id.ShouldBe(criado.GetProperty("id").GetGuid());
        paciente.Email.ShouldBe("bruno@exemplo.com");
        paciente.OrigemCadastro.ShouldBe(OrigemCadastro.Portal);
        paciente.UsuarioId.ShouldNotBeNull();
        var sessao = await SessaoAsync(bruno);
        sessao.GetProperty("cadastroPendente").GetBoolean().ShouldBeFalse();
        sessao.GetProperty("pacienteId").GetGuid().ShouldBe(paciente.Id);
        sessao.GetProperty("nome").GetString().ShouldBe("Bruno Lima"); // o nome passa a ser o do cadastro
    }

    [TestMethod]
    public async Task Cpf_de_outro_paciente_responde_422_generico_sem_revelar_o_cadastro()
    {
        await using var c = await Cenario.IniciarAsync();
        await CadastrarPacienteAsync(c, 123456789, "ana@exemplo.com");
        var outro = await EntrarComContaAsync(c, "outro@exemplo.com");

        var r = await outro.PostAsync(Completar, Dados.Paciente(Dados.Cpf(123456789), "outro@exemplo.com", "Ana", "Souza"));

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var corpo = await r.Content.ReadAsStringAsync();
        corpo.ShouldContain("portal.cadastro_nao_concluido");
        corpo.ShouldContain("Procure a recepção");
        corpo.ShouldNotContain("ana@exemplo.com");
        corpo.ShouldNotContain("CPF");
        (await c.Fabrica.ComoDonoAsync(db => db.Pacientes.CountAsync())).ShouldBe(1);
    }

    [TestMethod]
    public async Task Conta_ja_vinculada_responde_409_e_nao_cria_paciente()
    {
        await using var c = await Cenario.IniciarAsync();
        await CadastrarPacienteAsync(c, 123456789, "ana@exemplo.com");
        var ana = await EntrarComContaAsync(c, "ana@exemplo.com");

        var r = await ana.PostAsync(Completar, Dados.Paciente(Dados.Cpf(987654321), "ana@exemplo.com"));

        r.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Navegador.JsonAsync(r)).GetProperty("code").GetString().ShouldBe("portal.cadastro_ja_concluido");
        (await c.Fabrica.ComoDonoAsync(db => db.Pacientes.CountAsync())).ShouldBe(1);
    }

    [TestMethod]
    public async Task Perfil_interno_recebe_403_e_anonimo_401()
    {
        await using var c = await Cenario.IniciarAsync();
        var anonimo = c.Fabrica.NovoNavegador();
        (await anonimo.GetAsync("/api/v1/auth/sessao")).Dispose();

        (await c.Admin.PostAsync(Completar, Dados.Paciente(Dados.Cpf(1), "x@exemplo.com"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await anonimo.PostAsync(Completar, Dados.Paciente(Dados.Cpf(1), "x@exemplo.com"))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task Autocadastro_com_dados_invalidos_responde_400_por_campo()
    {
        await using var c = await Cenario.IniciarAsync();
        var bruno = await EntrarComContaAsync(c, "bruno@exemplo.com");

        var r = await bruno.PostAsync(Completar, Dados.Paciente("11111111111", "bruno@exemplo.com"));

        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(r)).GetProperty("errors").TryGetProperty("cpf", out _).ShouldBeTrue();
        (await c.Fabrica.ComoDonoAsync(db => db.Pacientes.CountAsync())).ShouldBe(0);
    }

    [TestMethod]
    public async Task Recepcao_altera_o_email_de_paciente_com_conta_e_o_login_acompanha()
    {
        await using var c = await Cenario.IniciarAsync();
        var ficha = await CadastrarPacienteAsync(c, 123456789, "ana@exemplo.com");
        var ana = await EntrarComContaAsync(c, "ana@exemplo.com");

        var r = await TrocarEmailAsync(c, ficha, 123456789, "ana.souza@exemplo.com");

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ana.GetAsync("/api/v1/auth/sessao")).StatusCode.ShouldBe(HttpStatusCode.NoContent); // sessão aberta foi revogada
        (await c.Fabrica.NovoNavegador().EntrarAsync("ana@exemplo.com", Senha)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var novo = c.Fabrica.NovoNavegador();
        (await novo.EntrarAsync("ana.souza@exemplo.com", Senha)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SessaoAsync(novo)).GetProperty("pacienteId").GetGuid().ShouldBe(ficha.GetProperty("id").GetGuid());
    }

    [TestMethod]
    public async Task Hu11_cpf_ja_cadastrado_com_outro_email_so_vincula_depois_que_a_recepcao_troca_o_email()
    {
        await using var c = await Cenario.IniciarAsync();
        var ficha = await CadastrarPacienteAsync(c, 123456789, "ana@exemplo.com");
        var outro = await EntrarComContaAsync(c, "outro@exemplo.com");
        (await outro.PostAsync(Completar, Dados.Paciente(Dados.Cpf(123456789), "outro@exemplo.com")))
            .StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        (await TrocarEmailAsync(c, ficha, 123456789, "outro@exemplo.com")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var sessao = await SessaoAsync(outro);
        sessao.GetProperty("pacienteId").GetGuid().ShouldBe(ficha.GetProperty("id").GetGuid());
        sessao.GetProperty("cadastroPendente").GetBoolean().ShouldBeFalse();
        (await c.Fabrica.ComoDonoAsync(db => db.Pacientes.CountAsync())).ShouldBe(1);
    }

    [TestMethod]
    public async Task Novo_email_de_outra_conta_responde_409_e_nada_muda()
    {
        await using var c = await Cenario.IniciarAsync();
        var ficha = await CadastrarPacienteAsync(c, 123456789, "ana@exemplo.com");
        await EntrarComContaAsync(c, "ana@exemplo.com");
        await EntrarComContaAsync(c, "bruno@exemplo.com");

        var r = await TrocarEmailAsync(c, ficha, 123456789, "bruno@exemplo.com");

        r.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Navegador.JsonAsync(r)).GetProperty("code").GetString().ShouldBe("paciente.email_duplicado");
        (await c.Fabrica.ComoDonoAsync(db => db.Pacientes.SingleAsync())).Email.ShouldBe("ana@exemplo.com");
        (await c.Fabrica.NovoNavegador().EntrarAsync("ana@exemplo.com", Senha)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task Cadastro_novo_pela_recepcao_vincula_a_conta_pendente_com_o_mesmo_email()
    {
        await using var c = await Cenario.IniciarAsync();
        var bruno = await EntrarComContaAsync(c, "bruno@exemplo.com");
        (await SessaoAsync(bruno)).GetProperty("cadastroPendente").GetBoolean().ShouldBeTrue();

        var ficha = await CadastrarPacienteAsync(c, 123456789, "bruno@exemplo.com", "Bruno");

        var sessao = await SessaoAsync(bruno);
        sessao.GetProperty("cadastroPendente").GetBoolean().ShouldBeFalse();
        sessao.GetProperty("pacienteId").GetGuid().ShouldBe(ficha.GetProperty("id").GetGuid());
    }
}
