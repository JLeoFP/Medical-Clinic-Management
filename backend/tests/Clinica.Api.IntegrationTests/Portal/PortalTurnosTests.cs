using System.Net;
using System.Text.Json;
using Clinica.Api.IntegrationTests.Agenda;
using Clinica.Api.IntegrationTests.Cadastros;
using Clinica.Api.IntegrationTests.Controles;
using Clinica.Api.IntegrationTests.Infra;
using Clinica.Domain.Agenda;
using Clinica.Domain.Auditoria;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.IntegrationTests.Portal;

/// <summary>
/// Cenário do portal de turnos: a paciente Ana (cadastrada pela Recepção) com conta confirmada e logada, mais o médico A
/// (segunda 08:00–10:00, 30 min) e o controle futuro. O relógio do teste é 2026-11-18 09:00 local; o turno de segunda
/// 2026-11-23 08:00 começa a 119 h, então o parâmetro de antecedência (máx. 168 h) é usado para simular "dentro do prazo".
/// </summary>
public sealed class CenarioPortalTurnos : IAsyncDisposable
{
    public const string EmailAna = "ana@exemplo.com";
    private const string Senha = "Senha123";

    public required CenarioControles Controles { get; init; }

    public required Navegador Ana { get; init; }

    public Cenario Base => Controles.Base.Agenda.Base;

    public Guid MedicoId => Controles.Base.MedicoAId;

    public Guid TipoId => Controles.Base.Agenda.TipoId;

    public static async Task<CenarioPortalTurnos> IniciarAsync()
    {
        var controles = await CenarioControles.IniciarAsync();
        var ana = await EntrarComContaAsync(controles.Base.Agenda.Base, EmailAna);
        return new CenarioPortalTurnos { Controles = controles, Ana = ana };
    }

    /// <summary>Cria a conta pelo portal, confirma o e-mail pelo link "enviado" e entra; vincula ao paciente de mesmo e-mail, se houver.</summary>
    public static async Task<Navegador> EntrarComContaAsync(Cenario c, string email)
    {
        var nav = c.Fabrica.NovoNavegador();
        (await nav.GetAsync("/api/v1/auth/sessao")).Dispose();
        (await nav.PostAsync("/api/v1/portal/cadastro", new { email, senha = Senha })).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var link = c.Fabrica.Emails.De("Confirmacao", email)[^1];
        (await nav.PostAsync("/api/v1/portal/cadastro/confirmar", new { usuarioId = link.UsuarioId, token = link.Token })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await nav.EntrarAsync(email, Senha)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return nav;
    }

    /// <summary>Marca pelo portal; <paramref name="pacienteIdNoCorpo"/> simula um cliente que tenta indicar outro paciente.</summary>
    public Task<HttpResponseMessage> MarcarAsync(string hora, Navegador? como = null, Guid? pacienteIdNoCorpo = null, string data = CenarioAgenda.Segunda) =>
        (como ?? Ana).PostAsync("/api/v1/portal/turnos", new { medicoId = MedicoId, tipoAtendimentoId = TipoId, inicio = CenarioAgenda.Hora(hora, data), pacienteId = pacienteIdNoCorpo });

    public async Task<Guid> MarcarOkAsync(string hora)
    {
        var r = await MarcarAsync(hora);
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await Navegador.JsonAsync(r)).GetProperty("id").GetGuid();
    }

    public Task<HttpResponseMessage> ReprogramarAsync(Guid id, string hora, Navegador? como = null) =>
        (como ?? Ana).EnviarAsync(HttpMethod.Put, $"/api/v1/portal/turnos/{id}/reprogramar", new { inicio = CenarioAgenda.Hora(hora) });

    public Task<HttpResponseMessage> CancelarAsync(Guid id, Navegador? como = null) =>
        (como ?? Ana).PostAsync($"/api/v1/portal/turnos/{id}/cancelar");

    public async Task<JsonElement[]> MeusTurnosAsync() =>
        [.. (await Navegador.JsonAsync(await Ana.GetAsync("/api/v1/portal/turnos"))).EnumerateArray()];

    public async Task<string[]> LivresAsync() =>
        [.. (await Navegador.JsonAsync(await Ana.GetAsync($"/api/v1/medicos/{MedicoId}/horarios-livres?data={CenarioAgenda.Segunda}")))
            .EnumerateArray().Select(h => h.GetString()![11..16])];

    /// <summary>Altera a antecedência mínima de cancelamento (API-45) mantendo os demais parâmetros.</summary>
    public async Task DefinirAntecedenciaAsync(int horas) =>
        (await Base.Admin.EnviarAsync(HttpMethod.Put, "/api/v1/parametros", new { janelaAgendaMeses = 2, descontoDinheiroPercentual = 10, antecedenciaCancelamentoHoras = horas }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

    public Task<Turno> TurnoNoBancoAsync(Guid id) => Base.Fabrica.ComoDonoAsync(db => db.Turnos.SingleAsync(t => t.Id == id));

    public async ValueTask DisposeAsync() => await Controles.DisposeAsync();
}

[TestClass]
public sealed class PortalMeusTurnosTests
{
    [TestMethod]
    public async Task Turno_marcado_pela_recepcao_aparece_e_so_os_da_paciente()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        (await c.Controles.MarcarAsync("08:00")).StatusCode.ShouldBe(HttpStatusCode.Created);
        var beto = await c.Controles.OutroPacienteAsync();
        (await c.Controles.MarcarAsync("08:30", pacienteId: beto)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var lista = await c.MeusTurnosAsync();

        var turno = lista.ShouldHaveSingleItem();
        turno.GetProperty("origem").GetString().ShouldBe("Recepcao");
        turno.GetProperty("status").GetString().ShouldBe("Agendado");
        turno.GetProperty("inicio").GetString().ShouldStartWith("2026-11-23T08:00:00-03:00");
        turno.GetProperty("medicoNome").GetString().ShouldBe("Dr. A");
        turno.GetProperty("tipoAtendimentoNome").GetString().ShouldBe("Consulta");
        turno.GetProperty("podeAlterar").GetBoolean().ShouldBeTrue();
        turno.TryGetProperty("pacienteId", out _).ShouldBeFalse();
    }

    [TestMethod]
    public async Task Paciente_sem_turnos_recebe_lista_vazia()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();

        (await c.MeusTurnosAsync()).ShouldBeEmpty();
    }

    [TestMethod]
    public async Task Pode_alterar_acompanha_a_antecedencia_configurada_e_a_situacao()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var id = await c.MarcarOkAsync("08:00");
        (await c.MeusTurnosAsync()).Single().GetProperty("podeAlterar").GetBoolean().ShouldBeTrue();

        await c.DefinirAntecedenciaAsync(120);
        (await c.MeusTurnosAsync()).Single().GetProperty("podeAlterar").GetBoolean().ShouldBeFalse();

        await c.DefinirAntecedenciaAsync(24);
        (await c.CancelarAsync(id)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.MeusTurnosAsync()).Single().GetProperty("podeAlterar").GetBoolean().ShouldBeFalse();
    }

    [TestMethod]
    public async Task Lista_ordena_por_inicio_e_inclui_cancelados()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        await c.MarcarOkAsync("09:00");
        var cancelado = await c.MarcarOkAsync("08:00");
        (await c.CancelarAsync(cancelado)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var lista = await c.MeusTurnosAsync();

        lista.Select(t => t.GetProperty("inicio").GetString()![11..16]).ShouldBe(["08:00", "09:00"]);
        lista[0].GetProperty("status").GetString().ShouldBe("Cancelado");
    }

    [TestMethod]
    public async Task Tipos_do_portal_trazem_so_id_e_nome_dos_ativos()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var tipo = await Navegador.JsonAsync(await c.Base.Admin.PostAsync("/api/v1/tipos-atendimento", new { nome = "Retorno", tarifaVigente = 100 }));
        var tipoId = tipo.GetProperty("id").GetGuid();
        var versao = (await Navegador.JsonAsync(await c.Base.Admin.GetAsync("/api/v1/tipos-atendimento"))).EnumerateArray()
            .Single(t => t.GetProperty("id").GetGuid() == tipoId).GetProperty("versao").GetUInt32();
        (await c.Base.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/tipos-atendimento/{tipoId}", new { nome = "Retorno", tarifaVigente = 100, ativo = false, versao }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var r = await c.Ana.GetAsync("/api/v1/portal/tipos-atendimento");

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        var lista = (await Navegador.JsonAsync(r)).EnumerateArray().ToList();
        lista.Select(t => t.GetProperty("nome").GetString()).ShouldBe(["Consulta"]);
        lista[0].EnumerateObject().Select(p => p.Name).Order().ShouldBe(["id", "nome"]);
    }

    [TestMethod]
    public async Task Perfil_interno_anonimo_e_cadastro_pendente_nao_acessam()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var pendente = await CenarioPortalTurnos.EntrarComContaAsync(c.Base, "bruno@exemplo.com");
        var anonimo = c.Base.Fabrica.NovoNavegador();
        (await anonimo.GetAsync("/api/v1/auth/sessao")).Dispose();

        foreach (var rota in new[] { "/api/v1/portal/turnos", "/api/v1/portal/tipos-atendimento" })
        {
            (await c.Base.Admin.GetAsync(rota)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await anonimo.GetAsync(rota)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var r = await pendente.GetAsync("/api/v1/portal/turnos");
        r.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("portal.cadastro_pendente");
        (await pendente.GetAsync("/api/v1/portal/tipos-atendimento")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}

[TestClass]
public sealed class PortalMarcacaoTests
{
    [TestMethod]
    public async Task Marcacao_valida_cria_turno_origem_portal_e_tira_o_horario_dos_livres()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        (await c.LivresAsync()).ShouldContain("08:30");

        var r = await c.MarcarAsync("08:30");

        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        var turno = await c.TurnoNoBancoAsync((await Navegador.JsonAsync(r)).GetProperty("id").GetGuid());
        (turno.Status, turno.Origem, turno.PacienteId).ShouldBe((StatusTurno.Agendado, OrigemTurno.Portal, c.Controles.PacienteId));
        (await c.LivresAsync()).ShouldNotContain("08:30");
    }

    [TestMethod]
    public async Task Paciente_do_corpo_e_ignorado_e_vale_o_da_sessao()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var beto = await c.Controles.OutroPacienteAsync();

        var r = await c.MarcarAsync("08:00", pacienteIdNoCorpo: beto);

        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await c.TurnoNoBancoAsync((await Navegador.JsonAsync(r)).GetProperty("id").GetGuid())).PacienteId.ShouldBe(c.Controles.PacienteId);
    }

    [TestMethod]
    public async Task Data_fora_da_janela_horario_ocupado_e_grade_invalida_respondem_com_o_codigo_de_dominio()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        (await c.Controles.MarcarAsync("09:00")).StatusCode.ShouldBe(HttpStatusCode.Created);

        var alem = await c.MarcarAsync("08:00", data: "2027-02-15");
        var ocupado = await c.MarcarAsync("09:00");
        var grade = await c.MarcarAsync("08:10");

        alem.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CenarioAgenda.CodigoAsync(alem)).ShouldBe("turno.fora_da_janela");
        ocupado.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CenarioAgenda.CodigoAsync(ocupado)).ShouldBe("turno.horario_ocupado");
        (await CenarioAgenda.CodigoAsync(grade)).ShouldBe("turno.horario_invalido");
        (await c.Base.Fabrica.ComoDonoAsync(db => db.Turnos.CountAsync())).ShouldBe(1);
    }

    [TestMethod]
    public async Task Cadastro_pendente_e_perfil_interno_recebem_403_e_nada_e_criado()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var pendente = await CenarioPortalTurnos.EntrarComContaAsync(c.Base, "bruno@exemplo.com");

        var r = await c.MarcarAsync("08:00", pendente);

        r.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("portal.cadastro_pendente");
        (await c.MarcarAsync("08:00", c.Base.Admin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await c.Base.Fabrica.ComoDonoAsync(db => db.Turnos.CountAsync())).ShouldBe(0);
    }

    [TestMethod]
    public async Task Duas_marcacoes_simultaneas_do_mesmo_horario_so_uma_vence()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var respostas = await Task.WhenAll(c.MarcarAsync("09:30"), c.MarcarAsync("09:30"));

        respostas.Select(r => (int)r.StatusCode).Order().ShouldBe([201, 409]);
        (await CenarioAgenda.CodigoAsync(respostas.Single(r => r.StatusCode == HttpStatusCode.Conflict))).ShouldBe("turno.horario_ocupado");
        (await c.Base.Fabrica.ComoDonoAsync(db => db.Turnos.CountAsync(t => t.Status != StatusTurno.Cancelado))).ShouldBe(1);
    }

    [TestMethod]
    public async Task Hu06_marcar_pelo_portal_vincula_o_controle_na_janela_e_cancelar_o_devolve()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var controleId = await c.Controles.ControleNaJanelaAsync();

        var id = await c.MarcarOkAsync("08:00");
        (await c.Controles.StatusAsync(controleId)).ShouldBe("Agendado");

        (await c.CancelarAsync(id)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.Controles.StatusAsync(controleId)).ShouldBe("NaJanela");
    }
}

[TestClass]
public sealed class PortalCancelamentoTests
{
    [TestMethod]
    public async Task Cancelamento_dentro_do_prazo_cancela_e_libera_o_horario()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var id = await c.MarcarOkAsync("08:00");

        var r = await c.CancelarAsync(id);

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Navegador.JsonAsync(r)).GetProperty("status").GetString().ShouldBe("Cancelado");
        (await c.LivresAsync()).ShouldContain("08:00");
    }

    [TestMethod]
    public async Task Fora_do_prazo_responde_422_com_orientacao_e_o_turno_permanece_agendado()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var id = await c.MarcarOkAsync("08:00");
        await c.DefinirAntecedenciaAsync(120); // o turno começa em 119 h

        var r = await c.CancelarAsync(id);

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var corpo = await Navegador.JsonAsync(r);
        corpo.GetProperty("code").GetString().ShouldBe("turno.antecedencia_insuficiente");
        corpo.GetProperty("detail").GetString()!.ShouldContain("clínica");
        (await c.TurnoNoBancoAsync(id)).Status.ShouldBe(StatusTurno.Agendado);
    }

    [TestMethod]
    public async Task Antecedencia_recebe_o_parametro_vigente_a_cada_requisicao()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var id = await c.MarcarOkAsync("08:00");
        await c.DefinirAntecedenciaAsync(120); // o turno começa em 119 h: a clínica passa a exigir mais

        (await c.CancelarAsync(id)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        await c.DefinirAntecedenciaAsync(48);
        (await c.CancelarAsync(id)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task Turno_alheio_e_inexistente_respondem_404_identico_e_o_turno_nao_muda()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var beto = await c.Controles.OutroPacienteAsync();
        var alheio = (await Navegador.JsonAsync(await c.Controles.MarcarAsync("08:00", pacienteId: beto))).GetProperty("id").GetGuid();

        var deAlheio = await c.CancelarAsync(alheio);
        var inexistente = await c.CancelarAsync(Guid.NewGuid());

        deAlheio.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        inexistente.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Navegador.JsonAsync(deAlheio)).GetProperty("detail").GetString()
            .ShouldBe((await Navegador.JsonAsync(inexistente)).GetProperty("detail").GetString());
        (await c.TurnoNoBancoAsync(alheio)).Status.ShouldBe(StatusTurno.Agendado);
        (await c.ReprogramarAsync(alheio, "09:00")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public async Task Turno_ja_cancelado_responde_status_invalido()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var id = await c.MarcarOkAsync("08:00");
        (await c.CancelarAsync(id)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var r = await c.CancelarAsync(id);

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("turno.status_invalido");
    }
}

[TestClass]
public sealed class PortalReprogramacaoTests
{
    [TestMethod]
    public async Task Reprogramacao_valida_mantem_o_id_e_libera_o_horario_antigo()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var id = await c.MarcarOkAsync("08:00");

        var r = await c.ReprogramarAsync(id, "09:00");

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Navegador.JsonAsync(r)).GetProperty("id").GetGuid().ShouldBe(id);
        (await c.TurnoNoBancoAsync(id)).Inicio.ShouldBe(new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero));
        (await c.LivresAsync()).ShouldContain("08:00");
        (await c.LivresAsync()).ShouldNotContain("09:00");
    }

    [TestMethod]
    public async Task Turno_atual_dentro_da_antecedencia_nao_muda_de_horario()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var id = await c.MarcarOkAsync("08:00");
        await c.DefinirAntecedenciaAsync(120);

        var r = await c.ReprogramarAsync(id, "09:00");

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("turno.antecedencia_insuficiente");
        (await c.TurnoNoBancoAsync(id)).Inicio.ShouldBe(new DateTimeOffset(2026, 11, 23, 11, 0, 0, TimeSpan.Zero));
    }

    [TestMethod]
    public async Task Novo_horario_ocupado_ou_fora_da_janela_preserva_o_turno_original()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var id = await c.MarcarOkAsync("08:00");
        (await c.Controles.MarcarAsync("09:00")).StatusCode.ShouldBe(HttpStatusCode.Created);

        var ocupado = await c.ReprogramarAsync(id, "09:00");
        var alem = await c.Ana.EnviarAsync(HttpMethod.Put, $"/api/v1/portal/turnos/{id}/reprogramar", new { inicio = CenarioAgenda.Hora("08:00", "2027-02-15") });

        ocupado.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CenarioAgenda.CodigoAsync(ocupado)).ShouldBe("turno.horario_ocupado");
        (await CenarioAgenda.CodigoAsync(alem)).ShouldBe("turno.fora_da_janela");
        (await c.TurnoNoBancoAsync(id)).Inicio.ShouldBe(new DateTimeOffset(2026, 11, 23, 11, 0, 0, TimeSpan.Zero));
    }

    [TestMethod]
    public async Task Reprogramar_turno_cancelado_responde_status_invalido()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var id = await c.MarcarOkAsync("08:00");
        (await c.CancelarAsync(id)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var r = await c.ReprogramarAsync(id, "09:00");

        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("turno.status_invalido");
    }
}

[TestClass]
public sealed class PortalAuditoriaTests
{
    [TestMethod]
    public async Task Trilha_dos_turnos_do_portal_identifica_a_conta_do_paciente()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();
        var id = await c.MarcarOkAsync("08:00");
        (await c.ReprogramarAsync(id, "09:00")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.CancelarAsync(id)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var usuarioId = (await c.Base.Fabrica.ComoDonoAsync(db => db.Pacientes.SingleAsync(p => p.Id == c.Controles.PacienteId))).UsuarioId;
        var registros = await c.Base.Fabrica.ComoDonoAsync(db => db.Auditoria.Where(a => a.Entidade == "Turno" && a.EntidadeId == id).OrderBy(a => a.OcorridoEm).ToListAsync());

        registros.Select(a => a.Acao).ShouldBe([AcaoAuditoria.Criacao, AcaoAuditoria.Alteracao, AcaoAuditoria.Alteracao]);
        registros.ShouldAllBe(a => a.UsuarioId == usuarioId && a.Perfil == "Paciente");
    }

    [TestMethod]
    public async Task Erros_do_portal_usam_problem_json_com_code()
    {
        await using var c = await CenarioPortalTurnos.IniciarAsync();

        var r = await c.CancelarAsync(Guid.NewGuid());

        r.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await Navegador.JsonAsync(r)).TryGetProperty("code", out _).ShouldBeTrue();
    }
}
