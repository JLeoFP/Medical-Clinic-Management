using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Clinica.Api.IntegrationTests.Cadastros;
using Clinica.Api.IntegrationTests.Infra;
using Clinica.Application.Common;
using Clinica.Domain.Agenda;
using Clinica.Domain.Auditoria;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Clinica.Api.IntegrationTests.Agenda;

/// <summary>Handler de teste que registra (ou recusa) os eventos de turno, como a change 1d fará.</summary>
public sealed class GravadorDeEventos : INotificationHandler<EventoPublicado<TurnoAgendado>>, INotificationHandler<EventoPublicado<TurnoCancelado>>
{
    public ConcurrentBag<object> Eventos { get; } = [];

    public bool Falhar { get; set; }

    public Task Handle(EventoPublicado<TurnoAgendado> n, CancellationToken ct) => Registrar(n.Evento);

    public Task Handle(EventoPublicado<TurnoCancelado> n, CancellationToken ct) => Registrar(n.Evento);

    private Task Registrar(object evento)
    {
        Eventos.Add(evento);
        return Falhar ? throw new InvalidOperationException("handler com defeito") : Task.CompletedTask;
    }
}

/// <summary>Cenário da agenda: médico com agenda de segunda 08:00–10:00 (30 min), tipo e paciente.</summary>
public sealed class CenarioAgenda : IAsyncDisposable
{
    // O relógio do teste é 2026-11-18 (quarta, 09:00 local); 2026-11-23 é a próxima segunda.
    public const string Segunda = "2026-11-23";

    public required Cenario Base { get; init; }

    public required GravadorDeEventos Eventos { get; init; }

    public required Guid MedicoId { get; init; }

    public required Guid TipoId { get; init; }

    public required Guid PacienteId { get; init; }

    public Navegador Admin => Base.Admin;

    public static async Task<CenarioAgenda> IniciarAsync()
    {
        var eventos = new GravadorDeEventos();
        var fabrica = new ApiFactory(await Ambiente.NovoBancoAsync())
        {
            Servicos = s =>
            {
                s.AddSingleton<INotificationHandler<EventoPublicado<TurnoAgendado>>>(eventos);
                s.AddSingleton<INotificationHandler<EventoPublicado<TurnoCancelado>>>(eventos);
            },
        };
        var admin = fabrica.NovoNavegador();
        (await admin.EntrarAsync(ApiFactory.EmailAdmin, ApiFactory.SenhaAdmin)).EnsureSuccessStatusCode();
        var cenario = new Cenario { Fabrica = fabrica, Admin = admin };

        var medico = await cenario.CriarMedicoAsync();
        var medicoId = medico.GetProperty("id").GetGuid();
        (await admin.EnviarAsync(HttpMethod.Put, $"/api/v1/medicos/{medicoId}/agenda", new
        {
            faixas = new[] { new { diaSemana = 1, horaInicio = "08:00:00", horaFim = "10:00:00", duracaoTurnoMin = 30 } },
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var tipo = await admin.PostAsync("/api/v1/tipos-atendimento", new { nome = "Consulta", tarifaVigente = 200 });
        var paciente = await admin.PostAsync("/api/v1/pacientes", new
        {
            nome = "Ana",
            sobrenome = "Silva",
            sexo = "Mulher",
            dataNascimento = "1990-05-10",
            cpf = "12345678909",
            email = "ana@exemplo.com",
            telefone = "11987654321",
            bairro = "Centro",
            logradouro = "Rua A",
            numero = "10",
        });
        return new CenarioAgenda
        {
            Base = cenario,
            Eventos = eventos,
            MedicoId = medicoId,
            TipoId = (await Navegador.JsonAsync(tipo)).GetProperty("id").GetGuid(),
            PacienteId = (await Navegador.JsonAsync(paciente)).GetProperty("id").GetGuid(),
        };
    }

    public static string Hora(string hora, string data = Segunda) => $"{data}T{hora}:00-03:00";

    public Task<HttpResponseMessage> MarcarAsync(string inicio, Navegador? como = null, Guid? tipoId = null, Guid? medicoId = null) =>
        (como ?? Admin).PostAsync("/api/v1/turnos", new { pacienteId = PacienteId, medicoId = medicoId ?? MedicoId, tipoAtendimentoId = tipoId ?? TipoId, inicio });

    public async Task<Guid> MarcarOkAsync(string inicio)
    {
        var r = await MarcarAsync(inicio);
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await Navegador.JsonAsync(r)).GetProperty("id").GetGuid();
    }

    public async Task<string[]> LivresAsync(string data = Segunda) =>
        [.. (await Navegador.JsonAsync(await Admin.GetAsync($"/api/v1/medicos/{MedicoId}/horarios-livres?data={data}")))
            .EnumerateArray().Select(h => h.GetString()![11..16])];

    public static async Task<string?> CodigoAsync(HttpResponseMessage r) => (await Navegador.JsonAsync(r)).GetProperty("code").GetString();

    public async ValueTask DisposeAsync() => await Base.DisposeAsync();
}

[TestClass]
public sealed class HorariosLivresTests
{
    [TestMethod]
    public async Task Slots_descontam_o_turno_e_o_cancelamento_libera_o_horario()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        (await c.LivresAsync()).ShouldBe(["08:00", "08:30", "09:00", "09:30"]);

        var id = await c.MarcarOkAsync(CenarioAgenda.Hora("08:30"));
        (await c.LivresAsync()).ShouldBe(["08:00", "09:00", "09:30"]);

        (await c.Admin.PostAsync($"/api/v1/turnos/{id}/cancelar", new { })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.LivresAsync()).ShouldBe(["08:00", "08:30", "09:00", "09:30"]);
    }

    [TestMethod]
    public async Task Data_alem_da_janela_responde_422_e_dia_sem_agenda_ou_passado_devolve_lista_vazia()
    {
        await using var c = await CenarioAgenda.IniciarAsync();

        var alem = await c.Admin.GetAsync($"/api/v1/medicos/{c.MedicoId}/horarios-livres?data=2027-02-15");
        alem.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CenarioAgenda.CodigoAsync(alem)).ShouldBe("turno.fora_da_janela");
        (await c.LivresAsync("2026-11-24")).ShouldBeEmpty(); // terça, sem faixa
        (await c.LivresAsync("2026-11-16")).ShouldBeEmpty(); // segunda já passada
    }

    [TestMethod]
    public async Task Ultimo_dia_da_janela_e_aceito_e_o_parametro_altera_o_limite()
    {
        await using var c = await CenarioAgenda.IniciarAsync();

        // 2027-01-18 = hoje + 2 meses (segunda): ainda dentro da janela.
        (await c.Admin.GetAsync($"/api/v1/medicos/{c.MedicoId}/horarios-livres?data=2027-01-18")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var r = await c.Admin.EnviarAsync(HttpMethod.Put, "/api/v1/parametros", new { janelaAgendaMeses = 1, descontoDinheiroPercentual = 10, antecedenciaCancelamentoHoras = 24 });
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.Admin.GetAsync($"/api/v1/medicos/{c.MedicoId}/horarios-livres?data=2027-01-18")).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [TestMethod]
    public async Task Medico_nao_consulta_horarios_livres()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        var medico = await c.Base.EntrarComoAsync("Medico");

        (await medico.GetAsync($"/api/v1/medicos/{c.MedicoId}/horarios-livres?data={CenarioAgenda.Segunda}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}

[TestClass]
public sealed class MarcacaoTests
{
    [TestMethod]
    public async Task Marcacao_valida_grava_turno_agendado_com_fim_e_origem_recepcao()
    {
        await using var c = await CenarioAgenda.IniciarAsync();

        var r = await c.MarcarAsync(CenarioAgenda.Hora("08:30"));

        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        var json = await Navegador.JsonAsync(r);
        json.GetProperty("status").GetString().ShouldBe("Agendado");
        json.GetProperty("fim").GetString()!.ShouldStartWith("2026-11-23T09:00:00");
        var t = await c.Base.Fabrica.ComoDonoAsync(db => db.Turnos.SingleAsync());
        (t.Origem, t.Inicio).ShouldBe((OrigemTurno.Recepcao, new DateTimeOffset(2026, 11, 23, 11, 30, 0, TimeSpan.Zero))); // 08:30 -03:00 gravado em UTC
    }

    [TestMethod]
    public async Task Marcacao_recusa_janela_grade_passado_e_inativos_com_o_codigo_de_dominio()
    {
        await using var c = await CenarioAgenda.IniciarAsync();

        async Task Espera(string inicio, string codigo, Guid? tipo = null)
        {
            var r = await c.MarcarAsync(inicio, tipoId: tipo);
            r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            (await CenarioAgenda.CodigoAsync(r)).ShouldBe(codigo);
        }

        await Espera(CenarioAgenda.Hora("08:00", "2027-02-15"), "turno.fora_da_janela");
        await Espera(CenarioAgenda.Hora("08:10"), "turno.horario_invalido");
        await Espera(CenarioAgenda.Hora("08:00", "2026-11-16"), "turno.no_passado");

        var tipo = await Navegador.JsonAsync(await c.Admin.PostAsync("/api/v1/tipos-atendimento", new { nome = "Retorno", tarifaVigente = 100 }));
        var tipoId = tipo.GetProperty("id").GetGuid();
        // A versão devolvida na criação ainda não reflete o commit; relê pela listagem.
        var versaoTipo = (await Navegador.JsonAsync(await c.Admin.GetAsync("/api/v1/tipos-atendimento"))).EnumerateArray()
            .Single(t => t.GetProperty("id").GetGuid() == tipoId).GetProperty("versao").GetUInt32();
        (await c.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/tipos-atendimento/{tipoId}", new { nome = "Retorno", tarifaVigente = 100, ativo = false, versao = versaoTipo }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        await Espera(CenarioAgenda.Hora("08:00"), "turno.tipo_inativo", tipoId);

        var medico = (await Navegador.JsonAsync(await c.Admin.GetAsync("/api/v1/medicos"))).EnumerateArray().Single(m => m.GetProperty("id").GetGuid() == c.MedicoId);
        var put = await c.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/medicos/{c.MedicoId}", new
        {
            nome = "Dra. Ana",
            especialidade = "Clínica geral",
            registroProfissional = "CRM-1",
            ativo = false,
            versao = medico.GetProperty("versao").GetUInt32(),
        });
        put.StatusCode.ShouldBe(HttpStatusCode.OK);
        await Espera(CenarioAgenda.Hora("08:00"), "turno.medico_inativo");
        (await c.Base.Fabrica.ComoDonoAsync(db => db.Turnos.CountAsync())).ShouldBe(0);
    }

    [TestMethod]
    public async Task Medico_e_paciente_nao_marcam_turno()
    {
        await using var c = await CenarioAgenda.IniciarAsync();

        (await c.MarcarAsync(CenarioAgenda.Hora("08:00"), await c.Base.EntrarComoAsync("Medico"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await c.MarcarAsync(CenarioAgenda.Hora("08:00"), await c.Base.EntrarComoAsync("Paciente"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task Horario_ocupado_responde_409_e_horario_de_turno_cancelado_e_aceito()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        var id = await c.MarcarOkAsync(CenarioAgenda.Hora("09:00"));

        var dup = await c.MarcarAsync(CenarioAgenda.Hora("09:00"));
        dup.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CenarioAgenda.CodigoAsync(dup)).ShouldBe("turno.horario_ocupado");

        (await c.Admin.PostAsync($"/api/v1/turnos/{id}/cancelar", new { })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.MarcarAsync(CenarioAgenda.Hora("09:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [TestMethod]
    public async Task Corrida_concorrente_gera_um_201_e_um_409_e_um_unico_evento()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        var inicio = CenarioAgenda.Hora("09:30");

        var respostas = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => c.MarcarAsync(inicio)));

        respostas.Select(r => (int)r.StatusCode).Order().ShouldBe([201, 409]);
        var perdedora = await Navegador.JsonAsync(respostas.Single(r => r.StatusCode == HttpStatusCode.Conflict));
        perdedora.GetProperty("code").GetString().ShouldBe("turno.horario_ocupado");
        perdedora.GetProperty("detail").GetString().ShouldBe("O horário já está ocupado para este médico."); // mesma mensagem pelo índice ou pela checagem prévia
        (await c.Base.Fabrica.ComoDonoAsync(db => db.Turnos.CountAsync(t => t.Status != StatusTurno.Cancelado))).ShouldBe(1);
        c.Eventos.Eventos.Count.ShouldBe(1); // a marcação perdedora não publica evento
    }
}

[TestClass]
public sealed class ReprogramarECancelarTests
{
    private static Task<HttpResponseMessage> Reprogramar(CenarioAgenda c, Guid id, string inicio, uint versao = 0) =>
        c.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/turnos/{id}/reprogramar", new { inicio, versao });

    private static async Task<uint> VersaoAsync(CenarioAgenda c, Guid id) =>
        (await Navegador.JsonAsync(await c.Admin.GetAsync($"/api/v1/turnos?data={CenarioAgenda.Segunda}")))
            .EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == id).GetProperty("versao").GetUInt32();

    [TestMethod]
    public async Task Reprogramacao_valida_mantem_o_id_e_libera_o_horario_antigo()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        var id = await c.MarcarOkAsync(CenarioAgenda.Hora("08:00"));

        var r = await Reprogramar(c, id, CenarioAgenda.Hora("09:00"), await VersaoAsync(c, id));

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Navegador.JsonAsync(r)).GetProperty("id").GetGuid().ShouldBe(id);
        (await c.LivresAsync()).ShouldBe(["08:00", "08:30", "09:30"]);
    }

    [TestMethod]
    public async Task Reprogramar_para_horario_ocupado_ou_fora_da_janela_falha_e_preserva_o_turno()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        var id = await c.MarcarOkAsync(CenarioAgenda.Hora("08:00"));
        await c.MarcarOkAsync(CenarioAgenda.Hora("09:00"));
        var versao = await VersaoAsync(c, id);

        var ocupado = await Reprogramar(c, id, CenarioAgenda.Hora("09:00"), versao);
        var alem = await Reprogramar(c, id, CenarioAgenda.Hora("08:00", "2027-02-15"), versao);

        ocupado.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CenarioAgenda.CodigoAsync(ocupado)).ShouldBe("turno.horario_ocupado");
        (await CenarioAgenda.CodigoAsync(alem)).ShouldBe("turno.fora_da_janela");
        (await c.Base.Fabrica.ComoDonoAsync(db => db.Turnos.SingleAsync(t => t.Id == id))).Inicio
            .ShouldBe(new DateTimeOffset(2026, 11, 23, 11, 0, 0, TimeSpan.Zero));
    }

    [TestMethod]
    public async Task Reprogramar_com_versao_antiga_responde_409_de_concorrencia()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        var id = await c.MarcarOkAsync(CenarioAgenda.Hora("08:00"));
        var versao = await VersaoAsync(c, id);
        (await Reprogramar(c, id, CenarioAgenda.Hora("08:30"), versao)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var r = await Reprogramar(c, id, CenarioAgenda.Hora("09:00"), versao);

        r.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("concorrencia.conflito");
    }

    [TestMethod]
    public async Task Cancelar_nao_exige_antecedencia_e_recusa_turno_ja_cancelado_ou_atendido()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        var id = await c.MarcarOkAsync(CenarioAgenda.Hora("08:00")); // 22 h antes: o portal exigiria 24 h, a Recepção não

        var primeiro = await c.Admin.PostAsync($"/api/v1/turnos/{id}/cancelar", new { motivo = "paciente desistiu" });
        var segundo = await c.Admin.PostAsync($"/api/v1/turnos/{id}/cancelar", new { });

        primeiro.StatusCode.ShouldBe(HttpStatusCode.OK);
        var t = await c.Base.Fabrica.ComoDonoAsync(db => db.Turnos.SingleAsync());
        (t.Status, t.MotivoCancelamento, t.CanceladoEm).ShouldBe((StatusTurno.Cancelado, "paciente desistiu", c.Base.Fabrica.Relogio.GetUtcNow()));
        segundo.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CenarioAgenda.CodigoAsync(segundo)).ShouldBe("turno.status_invalido");

        var outro = await c.MarcarOkAsync(CenarioAgenda.Hora("09:00"));
        await c.Base.Fabrica.ComoDonoAsync(db => db.Database.ExecuteSqlAsync($"update clinica.turnos set status='Atendido' where id={outro}"));
        (await CenarioAgenda.CodigoAsync(await c.Admin.PostAsync($"/api/v1/turnos/{outro}/cancelar", new { }))).ShouldBe("turno.status_invalido");
    }

    [TestMethod]
    public async Task Cancelamento_publica_o_evento_na_mesma_transacao()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        var id = await c.MarcarOkAsync(CenarioAgenda.Hora("08:00"));

        await c.Admin.PostAsync($"/api/v1/turnos/{id}/cancelar", new { });

        c.Eventos.Eventos.OfType<TurnoAgendado>().Count().ShouldBe(1);
        c.Eventos.Eventos.OfType<TurnoCancelado>().Single().TurnoId.ShouldBe(id);
    }

    [TestMethod]
    public async Task Handler_com_excecao_desfaz_a_marcacao()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        c.Eventos.Falhar = true;

        var r = await c.MarcarAsync(CenarioAgenda.Hora("08:00"));

        r.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await c.Base.Fabrica.ComoDonoAsync(db => db.Turnos.CountAsync())).ShouldBe(0);
    }
}

[TestClass]
public sealed class ConsultaEAuditoriaTests
{
    [TestMethod]
    public async Task Lista_ordenada_por_inicio_com_cancelados_e_leitura_para_o_medico()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        await c.MarcarOkAsync(CenarioAgenda.Hora("09:00"));
        var cancelado = await c.MarcarOkAsync(CenarioAgenda.Hora("08:00"));
        await c.Admin.PostAsync($"/api/v1/turnos/{cancelado}/cancelar", new { });
        await c.MarcarOkAsync(CenarioAgenda.Hora("08:30"));

        var medico = await c.Base.EntrarComoAsync("Medico");
        var r = await medico.GetAsync($"/api/v1/turnos?data={CenarioAgenda.Segunda}&medicoId={c.MedicoId}");

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        var lista = (await Navegador.JsonAsync(r)).EnumerateArray().ToList();
        lista.Select(t => t.GetProperty("inicio").GetString()![11..16]).ShouldBe(["08:00", "08:30", "09:00"]);
        lista[0].GetProperty("status").GetString().ShouldBe("Cancelado");
        lista[0].GetProperty("pacienteNome").GetString().ShouldBe("Ana Silva");
        (await c.Admin.GetAsync($"/api/v1/turnos?de={CenarioAgenda.Segunda}&ate=2026-11-29")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.Admin.GetAsync("/api/v1/turnos")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task Escrita_do_medico_responde_403()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        var id = await c.MarcarOkAsync(CenarioAgenda.Hora("08:00"));
        var medico = await c.Base.EntrarComoAsync("Medico");

        (await medico.PostAsync($"/api/v1/turnos/{id}/cancelar", new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await medico.EnviarAsync(HttpMethod.Put, $"/api/v1/turnos/{id}/reprogramar", new { inicio = CenarioAgenda.Hora("09:00"), versao = 0 })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task Criacao_de_turno_grava_usuario_e_correlation_id()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        var id = await c.MarcarOkAsync(CenarioAgenda.Hora("08:00"));

        var criacao = await c.Base.Fabrica.ComoDonoAsync(db =>
            db.Auditoria.SingleAsync(a => a.Entidade == "Turno" && a.EntidadeId == id && a.Acao == AcaoAuditoria.Criacao));

        criacao.UsuarioId.ShouldNotBeNull();
        criacao.CorrelationId.ShouldNotBeNullOrEmpty();
    }

    [TestMethod]
    public async Task Trilha_registra_criacao_e_cancelamento_com_antes_e_depois()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        var id = await c.MarcarOkAsync(CenarioAgenda.Hora("08:00"));
        await c.Admin.PostAsync($"/api/v1/turnos/{id}/cancelar", new { motivo = "x" });

        var registros = await c.Base.Fabrica.ComoDonoAsync(db => db.Auditoria.Where(a => a.Entidade == "Turno" && a.EntidadeId == id).OrderBy(a => a.OcorridoEm).ToListAsync());

        registros.Select(a => a.Acao).ShouldBe([AcaoAuditoria.Criacao, AcaoAuditoria.Alteracao]);
        registros[1].DadosAntes.ShouldNotBeNull().ShouldContain("status");
        registros[1].DadosDepois.ShouldNotBeNull().ShouldContain("motivo_cancelamento");
    }
}

[TestClass]
public sealed class TurnosPersistenciaTests
{
    private static string Insere(string status, string inicio, Guid medico, Guid paciente, Guid tipo) =>
        $"insert into clinica.turnos (id, paciente_id, medico_id, tipo_atendimento_id, inicio, fim, status, origem) " +
        $"values (gen_random_uuid(), '{paciente}', '{medico}', '{tipo}', '{inicio}', '{inicio}'::timestamptz + interval '30 minutes', '{status}', 'Recepcao')";

    [TestMethod]
    public async Task Indice_parcial_rejeita_duplicata_ativa_e_aceita_sobre_turno_cancelado()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        const string inicio = "2026-11-23 11:00:00+00";
        await using var conn = new NpgsqlConnection(Ambiente.ConexaoDono(c.Base.Fabrica.Banco));
        await conn.OpenAsync();
        async Task<int> Executa(string sql) { await using var cmd = new NpgsqlCommand(sql, conn); return await cmd.ExecuteNonQueryAsync(); }

        (await Executa(Insere("Cancelado", inicio, c.MedicoId, c.PacienteId, c.TipoId))).ShouldBe(1);
        (await Executa(Insere("Agendado", inicio, c.MedicoId, c.PacienteId, c.TipoId))).ShouldBe(1);
        var dup = await Should.ThrowAsync<PostgresException>(() => Executa(Insere("Agendado", inicio, c.MedicoId, c.PacienteId, c.TipoId)));
        dup.SqlState.ShouldBe("23505");
        dup.ConstraintName.ShouldBe("ux_turnos_medico_inicio");
        var check = await Should.ThrowAsync<PostgresException>(() => Executa(Insere("Outro", "2026-11-23 12:00:00+00", c.MedicoId, c.PacienteId, c.TipoId)));
        check.SqlState.ShouldBe("23514");
    }
}
