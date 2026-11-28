using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Clinica.Api.IntegrationTests.Infra;
using Clinica.Domain.Auditoria;
using Clinica.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Clinica.Api.IntegrationTests.Cadastros;

/// <summary>Cenário com a API, o administrador logado e atalhos para criar usuários de cada perfil.</summary>
public sealed class Cenario : IAsyncDisposable
{
    public const string Senha = "Senha123";

    public required ApiFactory Fabrica { get; init; }

    public required Navegador Admin { get; init; }

    public static async Task<Cenario> IniciarAsync()
    {
        var fabrica = new ApiFactory(await Ambiente.NovoBancoAsync());
        var admin = fabrica.NovoNavegador();
        (await admin.EntrarAsync(ApiFactory.EmailAdmin, ApiFactory.SenhaAdmin)).EnsureSuccessStatusCode();
        return new Cenario { Fabrica = fabrica, Admin = admin };
    }

    /// <summary>Cria o usuário (Paciente direto pelo Identity, pois a API recusa o perfil) e devolve o id.</summary>
    public async Task<Guid> CriarUsuarioAsync(string perfil, string email)
    {
        if (perfil == "Paciente")
        {
            using var escopo = Fabrica.Services.CreateScope();
            var um = escopo.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
            var u = new Usuario { UserName = email, Email = email, Nome = "Paciente" };
            (await um.CreateAsync(u, Senha)).Succeeded.ShouldBeTrue();
            await um.AddToRoleAsync(u, "Paciente");
            return u.Id;
        }

        var r = await Admin.PostAsync("/api/v1/usuarios", new { nome = $"Usuário {perfil}", email, perfil, senha = Senha });
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await Navegador.JsonAsync(r)).GetProperty("id").GetGuid();
    }

    /// <summary>Cria um usuário do perfil e devolve um navegador já autenticado como ele.</summary>
    public async Task<Navegador> EntrarComoAsync(string perfil)
    {
        var email = $"{perfil.ToLowerInvariant()}@clinica.test";
        await CriarUsuarioAsync(perfil, email);
        var nav = Fabrica.NovoNavegador();
        (await nav.EntrarAsync(email, Senha)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return nav;
    }

    /// <summary>Cria um médico vinculado a um novo usuário Médico e devolve seu JSON.</summary>
    public async Task<JsonElement> CriarMedicoAsync(string registro = "CRM-1")
    {
        var usuarioId = await CriarUsuarioAsync("Medico", $"med{Guid.NewGuid():N}@clinica.test");
        var r = await Admin.PostAsync("/api/v1/medicos", new { usuarioId, nome = "Dra. Ana", especialidade = "Clínica geral", registroProfissional = registro });
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await Navegador.JsonAsync(r);
    }

    public async ValueTask DisposeAsync() => await Fabrica.DisposeAsync();
}

[TestClass]
public sealed class AutorizacaoTests
{
    private static ClaimsPrincipal Como(string perfil) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Role, perfil)], "teste"));

    [TestMethod]
    [DataRow("Administrador", "Administrador", true)]
    [DataRow("Recepcao", "Administrador", false)]
    [DataRow("Medico", "Administrador", false)]
    [DataRow("Paciente", "Administrador", false)]
    [DataRow("Recepcao", "Recepcao", true)]
    [DataRow("Administrador", "Recepcao", false)]
    [DataRow("Medico", "Medico", true)]
    [DataRow("Recepcao", "Medico", false)]
    [DataRow("Administrador", "AdministradorOuRecepcao", true)]
    [DataRow("Recepcao", "AdministradorOuRecepcao", true)]
    [DataRow("Medico", "AdministradorOuRecepcao", false)]
    [DataRow("Administrador", "Interno", true)]
    [DataRow("Medico", "Interno", true)]
    [DataRow("Recepcao", "Interno", true)]
    [DataRow("Paciente", "Interno", false)]
    [DataRow("Medico", "ConteudoClinico", true)]
    [DataRow("Administrador", "ConteudoClinico", false)]
    [DataRow("Recepcao", "ConteudoClinico", false)]
    public async Task Policy_autoriza_apenas_os_perfis_previstos(string perfil, string policy, bool esperado)
    {
        await using var fabrica = new ApiFactory(await Ambiente.NovoBancoAsync());
        var auth = fabrica.Services.GetRequiredService<IAuthorizationService>();

        (await auth.AuthorizeAsync(Como(perfil), null, policy)).Succeeded.ShouldBe(esperado);
    }
}

[TestClass]
public sealed class MigrationCadastrosTests
{
    [TestMethod]
    public async Task Migration_em_banco_vazio_cria_tabelas_e_indices_unicos()
    {
        var banco = await Ambiente.NovoBancoVazioAsync();
        await using (var db = new Infrastructure.Persistence.ClinicaDbContext(
            new DbContextOptionsBuilder<Infrastructure.Persistence.ClinicaDbContext>().UseNpgsql(Ambiente.ConexaoDono(banco)).Options))
        {
            await db.Database.MigrateAsync();
        }

        await using var c = new NpgsqlConnection(Ambiente.ConexaoDono(banco));
        await c.OpenAsync();
        async Task<long> Contar(string sql)
        {
            await using var cmd = new NpgsqlCommand(sql, c);
            return (long)(await cmd.ExecuteScalarAsync())!;
        }

        (await Contar("select count(*) from information_schema.tables where table_schema='clinica' and table_name in ('medicos','agendas_medico','tipos_atendimento')")).ShouldBe(3);
        (await Contar("select count(*) from pg_indexes where schemaname='clinica' and indexdef like 'CREATE UNIQUE INDEX%' and " +
            "(indexdef like '%medicos%(registro_profissional)%' or indexdef like '%medicos%(usuario_id)%' or indexdef like '%tipos_atendimento%(nome)%')")).ShouldBe(3);
        (await Contar("select count(*) from pg_constraint where contype='c' and conname in ('ck_agendas_medico_dia','ck_agendas_medico_fim','ck_agendas_medico_duracao','ck_tipos_atendimento_tarifa')")).ShouldBe(4);
        (await Contar("select count(*) from pg_attribute a join pg_class t on t.oid=a.attrelid where t.relname='medicos' and a.attname='xmin'")).ShouldBe(1);
    }
}

[TestClass]
public sealed class UsuariosApiTests
{
    private const string Url = "/api/v1/usuarios";

    [TestMethod]
    public async Task Cria_usuario_recepcao_que_consegue_autenticar_e_aparece_na_lista()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarUsuarioAsync("Recepcao", "rec@clinica.test");

        (await c.Fabrica.NovoNavegador().EntrarAsync("rec@clinica.test", Cenario.Senha)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var lista = await Navegador.JsonAsync(await c.Admin.GetAsync($"{Url}?perfil=Recepcao"));
        lista.GetProperty("totalItems").GetInt32().ShouldBe(1);
        lista.GetProperty("items")[0].GetProperty("email").GetString().ShouldBe("rec@clinica.test");
    }

    [TestMethod]
    public async Task Lista_nao_inclui_pacientes()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarUsuarioAsync("Paciente", "pac@clinica.test");

        var lista = await Navegador.JsonAsync(await c.Admin.GetAsync(Url));

        lista.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("perfil").GetString()).ShouldBe(["Administrador"]);
    }

    [TestMethod]
    public async Task Email_duplicado_na_criacao_e_na_edicao_responde_409()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarUsuarioAsync("Recepcao", "a@clinica.test");
        var outro = await c.CriarUsuarioAsync("Recepcao", "b@clinica.test");

        var criar = await c.Admin.PostAsync(Url, new { nome = "X", email = "a@clinica.test", perfil = "Recepcao", senha = Cenario.Senha });
        var editar = await c.Admin.EnviarAsync(HttpMethod.Put, $"{Url}/{outro}", new { nome = "X", email = "a@clinica.test", perfil = "Recepcao" });

        criar.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Navegador.JsonAsync(criar)).GetProperty("code").GetString().ShouldBe("usuario.email_duplicado");
        editar.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Navegador.JsonAsync(editar)).GetProperty("code").GetString().ShouldBe("usuario.email_duplicado");
    }

    [TestMethod]
    public async Task Senha_fora_da_politica_responde_400_no_campo_senha()
    {
        await using var c = await Cenario.IniciarAsync();

        var r = await c.Admin.PostAsync(Url, new { nome = "X", email = "x@clinica.test", perfil = "Recepcao", senha = "curta" });

        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(r)).GetProperty("errors").TryGetProperty("senha", out _).ShouldBeTrue();
    }

    [TestMethod]
    public async Task Perfil_paciente_e_recusado_no_campo_perfil()
    {
        await using var c = await Cenario.IniciarAsync();

        var r = await c.Admin.PostAsync(Url, new { nome = "X", email = "x@clinica.test", perfil = "Paciente", senha = Cenario.Senha });

        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(r)).GetProperty("errors").TryGetProperty("perfil", out _).ShouldBeTrue();
    }

    [TestMethod]
    public async Task Edita_nome_e_perfil_e_revoga_a_sessao_do_usuario()
    {
        await using var c = await Cenario.IniciarAsync();
        var id = await c.CriarUsuarioAsync("Recepcao", "rec@clinica.test");
        var nav = c.Fabrica.NovoNavegador();
        (await nav.EntrarAsync("rec@clinica.test", Cenario.Senha)).EnsureSuccessStatusCode();

        var r = await c.Admin.EnviarAsync(HttpMethod.Put, $"{Url}/{id}", new { nome = "Novo nome", email = "rec@clinica.test", perfil = "Medico" });

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        var json = await Navegador.JsonAsync(r);
        json.GetProperty("nome").GetString().ShouldBe("Novo nome");
        json.GetProperty("perfil").GetString().ShouldBe("Medico");
        (await nav.GetAsync("/api/v1/auth/sessao")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TestMethod]
    public async Task Usuario_desativado_nao_autentica_e_sessao_aberta_e_revogada()
    {
        await using var c = await Cenario.IniciarAsync();
        var id = await c.CriarUsuarioAsync("Recepcao", "rec@clinica.test");
        var aberta = c.Fabrica.NovoNavegador();
        (await aberta.EntrarAsync("rec@clinica.test", Cenario.Senha)).EnsureSuccessStatusCode();

        (await c.Admin.PostAsync($"{Url}/{id}/desativar")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await c.Fabrica.NovoNavegador().EntrarAsync("rec@clinica.test", Cenario.Senha)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await aberta.GetAsync("/api/v1/medicos")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var lista = await Navegador.JsonAsync(await c.Admin.GetAsync($"{Url}?ativo=false"));
        lista.GetProperty("totalItems").GetInt32().ShouldBe(1);
    }

    [TestMethod]
    public async Task Administrador_nao_desativa_a_si_mesmo()
    {
        await using var c = await Cenario.IniciarAsync();
        var meuId = await c.Fabrica.ComoDonoAsync(db => db.Users.Select(u => u.Id).SingleAsync());

        var r = await c.Admin.PostAsync($"{Url}/{meuId}/desativar");

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await Navegador.JsonAsync(r)).GetProperty("code").GetString().ShouldBe("usuario.autodesativacao");
    }

    [TestMethod]
    public async Task Desativar_ou_editar_usuario_inexistente_ou_paciente_responde_404()
    {
        await using var c = await Cenario.IniciarAsync();
        var paciente = await c.CriarUsuarioAsync("Paciente", "pac@clinica.test");

        (await c.Admin.PostAsync($"{Url}/{Guid.NewGuid()}/desativar")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await c.Admin.PostAsync($"{Url}/{paciente}/desativar")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestMethod]
    [DataRow("Recepcao")]
    [DataRow("Medico")]
    public async Task Outros_perfis_recebem_403(string perfil)
    {
        await using var c = await Cenario.IniciarAsync();
        var nav = await c.EntrarComoAsync(perfil);

        (await nav.GetAsync(Url)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await nav.PostAsync(Url, new { nome = "X", email = "x@clinica.test", perfil = "Recepcao", senha = Cenario.Senha })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await nav.PostAsync($"{Url}/{Guid.NewGuid()}/desativar")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}

[TestClass]
public sealed class MedicosApiTests
{
    private static object Faixa(int dia, string ini, string fim, int dur = 30) =>
        new { diaSemana = dia, horaInicio = ini, horaFim = fim, duracaoTurnoMin = dur };

    [TestMethod]
    public async Task Cadastra_medico_e_lista_apenas_ativos_a_qualquer_autenticado()
    {
        await using var c = await Cenario.IniciarAsync();
        var medico = await c.CriarMedicoAsync();
        var rec = await c.EntrarComoAsync("Recepcao");

        var lista = await Navegador.JsonAsync(await rec.GetAsync("/api/v1/medicos"));
        lista.GetArrayLength().ShouldBe(1);

        var versao = lista[0].GetProperty("versao").GetUInt32();
        var edit = await c.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/medicos/{medico.GetProperty("id").GetGuid()}",
            new { nome = "Dra. Ana", especialidade = "Clínica geral", registroProfissional = "CRM-1", ativo = false, versao });
        edit.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Navegador.JsonAsync(await rec.GetAsync("/api/v1/medicos"))).GetArrayLength().ShouldBe(0);
        (await Navegador.JsonAsync(await c.Admin.GetAsync("/api/v1/medicos?incluirInativos=true"))).GetArrayLength().ShouldBe(1);
        (await Navegador.JsonAsync(await rec.GetAsync("/api/v1/medicos?incluirInativos=true"))).GetArrayLength().ShouldBe(0);
    }

    [TestMethod]
    public async Task Registro_profissional_duplicado_responde_409()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarMedicoAsync("CRM-1");
        var outroUsuario = await c.CriarUsuarioAsync("Medico", "outro@clinica.test");

        var r = await c.Admin.PostAsync("/api/v1/medicos", new { usuarioId = outroUsuario, nome = "B", especialidade = "X", registroProfissional = "CRM-1" });

        r.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Navegador.JsonAsync(r)).GetProperty("code").GetString().ShouldBe("medico.registro_duplicado");
    }

    [TestMethod]
    public async Task Usuario_sem_perfil_medico_ou_ja_vinculado_responde_422()
    {
        await using var c = await Cenario.IniciarAsync();
        var recepcao = await c.CriarUsuarioAsync("Recepcao", "rec@clinica.test");
        var medico = await c.CriarMedicoAsync("CRM-1");

        var semPerfil = await c.Admin.PostAsync("/api/v1/medicos", new { usuarioId = recepcao, nome = "B", especialidade = "X", registroProfissional = "CRM-2" });
        var vinculado = await c.Admin.PostAsync("/api/v1/medicos", new { usuarioId = medico.GetProperty("usuarioId").GetGuid(), nome = "B", especialidade = "X", registroProfissional = "CRM-3" });

        foreach (var r in new[] { semPerfil, vinculado })
        {
            r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            (await Navegador.JsonAsync(r)).GetProperty("code").GetString().ShouldBe("medico.usuario_invalido");
        }
    }

    [TestMethod]
    public async Task Agenda_e_substituida_por_inteiro_e_lida_por_administrador_e_recepcao()
    {
        await using var c = await Cenario.IniciarAsync();
        var id = (await c.CriarMedicoAsync()).GetProperty("id").GetGuid();
        var url = $"/api/v1/medicos/{id}/agenda";

        (await c.Admin.EnviarAsync(HttpMethod.Put, url, new { faixas = new[] { Faixa(1, "08:00:00", "12:00:00") } })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.Admin.EnviarAsync(HttpMethod.Put, url, new { faixas = new[] { Faixa(1, "08:00:00", "12:00:00"), Faixa(3, "14:00:00", "18:00:00", 45) } })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.Admin.EnviarAsync(HttpMethod.Put, url, new { faixas = new[] { Faixa(3, "14:00:00", "18:00:00", 45) } })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var rec = await c.EntrarComoAsync("Recepcao");
        var agenda = await Navegador.JsonAsync(await rec.GetAsync(url));
        agenda.GetArrayLength().ShouldBe(1);
        agenda[0].GetProperty("diaSemana").GetInt32().ShouldBe(3);
        agenda[0].GetProperty("duracaoTurnoMin").GetInt32().ShouldBe(45);
    }

    [TestMethod]
    public async Task Faixas_sobrepostas_respondem_422_e_preservam_a_agenda_anterior()
    {
        await using var c = await Cenario.IniciarAsync();
        var id = (await c.CriarMedicoAsync()).GetProperty("id").GetGuid();
        var url = $"/api/v1/medicos/{id}/agenda";
        (await c.Admin.EnviarAsync(HttpMethod.Put, url, new { faixas = new[] { Faixa(1, "08:00:00", "12:00:00") } })).EnsureSuccessStatusCode();

        var r = await c.Admin.EnviarAsync(HttpMethod.Put, url, new { faixas = new[] { Faixa(2, "08:00:00", "12:00:00"), Faixa(2, "11:00:00", "14:00:00") } });

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await Navegador.JsonAsync(r)).GetProperty("code").GetString().ShouldBe("agenda.faixas_sobrepostas");
        var agenda = await Navegador.JsonAsync(await c.Admin.GetAsync(url));
        agenda.GetArrayLength().ShouldBe(1);
        agenda[0].GetProperty("diaSemana").GetInt32().ShouldBe(1);
    }

    [TestMethod]
    public async Task Fim_antes_do_inicio_e_duracao_fora_do_limite_respondem_400_por_campo()
    {
        await using var c = await Cenario.IniciarAsync();
        var id = (await c.CriarMedicoAsync()).GetProperty("id").GetGuid();

        var r = await c.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/medicos/{id}/agenda",
            new { faixas = new[] { Faixa(1, "12:00:00", "08:00:00", 4), Faixa(2, "08:00:00", "12:00:00", 241) } });

        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var erros = (await Navegador.JsonAsync(r)).GetProperty("errors");
        erros.EnumerateObject().Select(p => p.Name).ShouldContain(n => n.StartsWith("faixas[0]", StringComparison.Ordinal) && n.Contains("HoraFim"));
        erros.EnumerateObject().Select(p => p.Name).ShouldContain(n => n.Contains("DuracaoTurnoMin"));
    }

    [TestMethod]
    public async Task Edicao_com_versao_desatualizada_responde_409()
    {
        await using var c = await Cenario.IniciarAsync();
        var criado = await c.CriarMedicoAsync();
        var id = criado.GetProperty("id").GetGuid();
        var versao = (await Navegador.JsonAsync(await c.Admin.GetAsync("/api/v1/medicos")))[0].GetProperty("versao").GetUInt32();
        object Corpo(string nome) => new { nome, especialidade = "Clínica geral", registroProfissional = "CRM-1", ativo = true, versao };

        (await c.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/medicos/{id}", Corpo("Primeira"))).StatusCode.ShouldBe(HttpStatusCode.OK);
        var segunda = await c.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/medicos/{id}", Corpo("Segunda"));

        segunda.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Navegador.JsonAsync(segunda)).GetProperty("code").GetString().ShouldBe("concorrencia.conflito");
    }

    [TestMethod]
    [DataRow("Recepcao")]
    [DataRow("Medico")]
    public async Task Escrita_e_negada_a_outros_perfis_e_agenda_so_a_administrador_e_recepcao(string perfil)
    {
        await using var c = await Cenario.IniciarAsync();
        var id = (await c.CriarMedicoAsync()).GetProperty("id").GetGuid();
        var nav = await c.EntrarComoAsync(perfil);

        (await nav.PostAsync("/api/v1/medicos", new { usuarioId = Guid.NewGuid(), nome = "X", especialidade = "X", registroProfissional = "X" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await nav.EnviarAsync(HttpMethod.Put, $"/api/v1/medicos/{id}/agenda", new { faixas = Array.Empty<object>() })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await nav.GetAsync($"/api/v1/medicos/{id}/agenda")).StatusCode.ShouldBe(perfil == "Recepcao" ? HttpStatusCode.OK : HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task Lista_exige_autenticacao()
    {
        await using var c = await Cenario.IniciarAsync();

        (await c.Fabrica.NovoNavegador().GetAsync("/api/v1/medicos")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}

[TestClass]
public sealed class TiposAtendimentoApiTests
{
    private const string Url = "/api/v1/tipos-atendimento";

    private static async Task<JsonElement> CriarAsync(Cenario c, string nome = "Consulta", decimal tarifa = 200m)
    {
        var r = await c.Admin.PostAsync(Url, new { nome, tarifaVigente = tarifa });
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await Navegador.JsonAsync(r);
    }

    [TestMethod]
    public async Task Cria_tipo_e_lista_para_recepcao_e_medico()
    {
        await using var c = await Cenario.IniciarAsync();
        await CriarAsync(c);

        foreach (var perfil in new[] { "Recepcao", "Medico" })
        {
            var lista = await Navegador.JsonAsync(await (await c.EntrarComoAsync(perfil)).GetAsync(Url));
            lista.GetArrayLength().ShouldBe(1);
            lista[0].GetProperty("tarifaVigente").GetDecimal().ShouldBe(200m);
        }
    }

    [TestMethod]
    public async Task Nome_duplicado_responde_409_e_tarifa_negativa_400()
    {
        await using var c = await Cenario.IniciarAsync();
        await CriarAsync(c);

        var duplicado = await c.Admin.PostAsync(Url, new { nome = "Consulta", tarifaVigente = 10m });
        var negativa = await c.Admin.PostAsync(Url, new { nome = "Controle", tarifaVigente = -1m });

        duplicado.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Navegador.JsonAsync(duplicado)).GetProperty("code").GetString().ShouldBe("tipo_atendimento.nome_duplicado");
        negativa.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(negativa)).GetProperty("errors").TryGetProperty("tarifaVigente", out _).ShouldBeTrue();
    }

    [TestMethod]
    public async Task Alteracao_de_tarifa_e_auditada_com_antes_e_depois()
    {
        await using var c = await Cenario.IniciarAsync();
        var tipo = await CriarAsync(c);
        var id = tipo.GetProperty("id").GetGuid();
        var versao = (await Navegador.JsonAsync(await c.Admin.GetAsync(Url)))[0].GetProperty("versao").GetUInt32();

        var r = await c.Admin.EnviarAsync(HttpMethod.Put, $"{Url}/{id}", new { nome = "Consulta", tarifaVigente = 250m, ativo = true, versao });

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        var registro = await c.Fabrica.ComoDonoAsync(db => db.Auditoria
            .SingleAsync(a => a.Entidade == "TipoAtendimento" && a.EntidadeId == id && a.Acao == AcaoAuditoria.Alteracao));
        JsonDocument.Parse(registro.DadosAntes!).RootElement.GetProperty("tarifa_vigente").GetDecimal().ShouldBe(200m);
        JsonDocument.Parse(registro.DadosDepois!).RootElement.GetProperty("tarifa_vigente").GetDecimal().ShouldBe(250m);
        registro.UsuarioId.ShouldNotBeNull();
    }

    [TestMethod]
    public async Task Tipo_inativo_sai_da_listagem_dos_perfis_internos()
    {
        await using var c = await Cenario.IniciarAsync();
        var id = (await CriarAsync(c)).GetProperty("id").GetGuid();
        var versao = (await Navegador.JsonAsync(await c.Admin.GetAsync(Url)))[0].GetProperty("versao").GetUInt32();

        (await c.Admin.EnviarAsync(HttpMethod.Put, $"{Url}/{id}", new { nome = "Consulta", tarifaVigente = 200m, ativo = false, versao })).EnsureSuccessStatusCode();

        var rec = await c.EntrarComoAsync("Recepcao");
        (await Navegador.JsonAsync(await rec.GetAsync(Url))).GetArrayLength().ShouldBe(0);
        (await Navegador.JsonAsync(await rec.GetAsync($"{Url}?incluirInativos=true"))).GetArrayLength().ShouldBe(0);
        (await Navegador.JsonAsync(await c.Admin.GetAsync($"{Url}?incluirInativos=true"))).GetArrayLength().ShouldBe(1);
    }

    [TestMethod]
    [DataRow("Recepcao")]
    [DataRow("Medico")]
    public async Task Escrita_e_negada_a_recepcao_e_medico_mas_a_listagem_continua(string perfil)
    {
        await using var c = await Cenario.IniciarAsync();
        var id = (await CriarAsync(c)).GetProperty("id").GetGuid();
        var nav = await c.EntrarComoAsync(perfil);

        (await nav.GetAsync(Url)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await nav.PostAsync(Url, new { nome = "X", tarifaVigente = 1m })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await nav.EnviarAsync(HttpMethod.Put, $"{Url}/{id}", new { nome = "X", tarifaVigente = 1m, ativo = true, versao = 0 })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}

[TestClass]
public sealed class ParametrosApiTests
{
    private const string Url = "/api/v1/parametros";

    [TestMethod]
    public async Task Banco_recem_migrado_devolve_os_padroes_a_qualquer_perfil_interno()
    {
        await using var c = await Cenario.IniciarAsync();
        var rec = await c.EntrarComoAsync("Recepcao");

        var json = await Navegador.JsonAsync(await rec.GetAsync(Url));

        json.GetProperty("janelaAgendaMeses").GetInt32().ShouldBe(2);
        json.GetProperty("descontoDinheiroPercentual").GetDecimal().ShouldBe(10m);
        json.GetProperty("antecedenciaCancelamentoHoras").GetInt32().ShouldBe(24);
    }

    [TestMethod]
    public async Task Alteracao_valida_invalida_o_cache_e_e_auditada_com_antes_e_depois()
    {
        await using var c = await Cenario.IniciarAsync();
        (await c.Admin.GetAsync(Url)).EnsureSuccessStatusCode(); // popula o cache

        var r = await c.Admin.EnviarAsync(HttpMethod.Put, Url, new { janelaAgendaMeses = 3, descontoDinheiroPercentual = 10, antecedenciaCancelamentoHoras = 24 });

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Navegador.JsonAsync(await c.Admin.GetAsync(Url))).GetProperty("janelaAgendaMeses").GetInt32().ShouldBe(3);
        var registros = await c.Fabrica.ComoDonoAsync(db => db.Auditoria.Where(a => a.Entidade.StartsWith("Parametro")).ToListAsync());
        var alteracao = registros.Single();
        alteracao.Entidade.ShouldBe("Parametro:janela_agenda_meses");
        alteracao.Acao.ShouldBe(AcaoAuditoria.Alteracao);
        JsonDocument.Parse(alteracao.DadosAntes!).RootElement.GetProperty("valor").GetString().ShouldBe("2");
        JsonDocument.Parse(alteracao.DadosDepois!).RootElement.GetProperty("valor").GetString().ShouldBe("3");
        alteracao.UsuarioId.ShouldNotBeNull();
    }

    [TestMethod]
    [DataRow(13, 10, 24, "janelaAgendaMeses")]
    [DataRow(2, 101, 24, "descontoDinheiroPercentual")]
    [DataRow(2, 10, 169, "antecedenciaCancelamentoHoras")]
    public async Task Valor_fora_da_faixa_responde_400_e_nao_altera_nada(int janela, int desconto, int horas, string campo)
    {
        await using var c = await Cenario.IniciarAsync();

        var r = await c.Admin.EnviarAsync(HttpMethod.Put, Url, new { janelaAgendaMeses = janela, descontoDinheiroPercentual = desconto, antecedenciaCancelamentoHoras = horas });

        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(r)).GetProperty("errors").TryGetProperty(campo, out _).ShouldBeTrue();
        (await Navegador.JsonAsync(await c.Admin.GetAsync(Url))).GetProperty("janelaAgendaMeses").GetInt32().ShouldBe(2);
    }

    [TestMethod]
    [DataRow("Recepcao")]
    [DataRow("Medico")]
    public async Task Alterar_e_negado_a_recepcao_e_medico(string perfil)
    {
        await using var c = await Cenario.IniciarAsync();
        var nav = await c.EntrarComoAsync(perfil);

        (await nav.EnviarAsync(HttpMethod.Put, Url, new { janelaAgendaMeses = 3, descontoDinheiroPercentual = 10, antecedenciaCancelamentoHoras = 24 }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task Paciente_nao_consulta_os_parametros()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarUsuarioAsync("Paciente", "pac@clinica.test");
        var nav = c.Fabrica.NovoNavegador();
        (await nav.EntrarAsync("pac@clinica.test", Cenario.Senha)).EnsureSuccessStatusCode();

        (await nav.GetAsync(Url)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
