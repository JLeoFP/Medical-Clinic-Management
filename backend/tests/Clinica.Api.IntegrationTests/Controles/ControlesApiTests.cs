using System.Net;
using System.Text.Json;
using Clinica.Api.IntegrationTests.Agenda;
using Clinica.Api.IntegrationTests.Cadastros;
using Clinica.Api.IntegrationTests.Infra;
using Clinica.Api.IntegrationTests.Prontuario;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.IntegrationTests.Controles;

/// <summary>Cenário de controles: dois médicos, a paciente Ana, a Recepção logada e helpers de controle.</summary>
public sealed class CenarioControles : IAsyncDisposable
{
    public required CenarioProntuario Base { get; init; }

    public required Navegador Recepcao { get; init; }

    public Navegador DrA => Base.DrA;

    public Navegador Admin => Base.Agenda.Admin;

    public Guid PacienteId => Base.PacienteId;

    public static async Task<CenarioControles> IniciarAsync()
    {
        var b = await CenarioProntuario.IniciarAsync();
        return new CenarioControles { Base = b, Recepcao = await b.Agenda.Base.EntrarComoAsync("Recepcao") };
    }

    /// <summary>Registra uma evolução do Dr. A com o próximo controle e devolve o corpo da resposta 201.</summary>
    public async Task<JsonElement> EvoluirAsync(object? proximoControle, Navegador? como = null, Guid? pacienteId = null, Guid? turnoId = null)
    {
        var r = await Base.RegistrarAsync(como ?? DrA, new { motivo = "Controle", turnoId, proximoControle }, pacienteId);
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await Navegador.JsonAsync(r);
    }

    public async Task<Guid> ControleNaJanelaAsync() =>
        (await EvoluirAsync(new { quantidade = 1, unidade = "Meses" })).GetProperty("controle").GetProperty("id").GetGuid();

    public async Task<JsonElement[]> ListaTrabalhoAsync() =>
        [.. (await Navegador.JsonAsync(await Recepcao.GetAsync("/api/v1/controles/lista-trabalho"))).EnumerateArray()];

    public async Task<string> StatusAsync(Guid controleId)
    {
        var pagina = await Navegador.JsonAsync(await Admin.GetAsync("/api/v1/controles?pageSize=100"));
        return pagina.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == controleId).GetProperty("status").GetString()!;
    }

    public Task<HttpResponseMessage> MarcarAsync(string hora, Guid? controleId = null, Guid? pacienteId = null) =>
        Recepcao.PostAsync("/api/v1/turnos", new
        {
            pacienteId = pacienteId ?? PacienteId,
            medicoId = Base.MedicoAId,
            tipoAtendimentoId = Base.Agenda.TipoId,
            inicio = CenarioAgenda.Hora(hora),
            controleId,
        });

    public async Task<Guid> OutroPacienteAsync()
    {
        var r = await Admin.PostAsync("/api/v1/pacientes", new
        {
            nome = "Beto",
            sobrenome = "Souza",
            sexo = "Homem",
            dataNascimento = "1985-01-02",
            cpf = "52998224725",
            email = "beto@exemplo.com",
            telefone = "11911112222",
            bairro = "Centro",
            logradouro = "Rua B",
            numero = "20",
        });
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await Navegador.JsonAsync(r)).GetProperty("id").GetGuid();
    }

    public async ValueTask DisposeAsync() => await Base.DisposeAsync();
}

[TestClass]
public sealed class CriacaoDeControleTests
{
    [TestMethod]
    public async Task HU01_seis_meses_cria_controle_pendente_em_2027_05_18_sem_sugestao()
    {
        await using var c = await CenarioControles.IniciarAsync();

        var corpo = await c.EvoluirAsync(new { quantidade = 6, unidade = "Meses" });

        corpo.GetProperty("controle").GetProperty("dataPrevista").GetString().ShouldBe("2027-05-18");
        corpo.GetProperty("controle").GetProperty("status").GetString().ShouldBe("Pendente");
        corpo.GetProperty("sugestaoAgendamento").ValueKind.ShouldBe(JsonValueKind.Null);
        (await c.StatusAsync(corpo.GetProperty("controle").GetProperty("id").GetGuid())).ShouldBe("Pendente");
    }

    [TestMethod]
    public async Task HU01_um_mes_nasce_na_janela_com_ate_cinco_horarios_proximos_de_2026_12_18()
    {
        await using var c = await CenarioControles.IniciarAsync();

        var corpo = await c.EvoluirAsync(new { quantidade = 1, unidade = "Meses" });

        corpo.GetProperty("controle").GetProperty("dataPrevista").GetString().ShouldBe("2026-12-18");
        corpo.GetProperty("controle").GetProperty("status").GetString().ShouldBe("NaJanela");
        var sugestao = corpo.GetProperty("sugestaoAgendamento").EnumerateArray().Select(h => h.GetString()!).ToArray();
        sugestao.ShouldBe(
        [
            "2026-12-21T08:00:00-03:00", "2026-12-21T08:30:00-03:00", "2026-12-21T09:00:00-03:00", "2026-12-21T09:30:00-03:00", "2026-12-28T08:00:00-03:00",
        ]);
    }

    [TestMethod]
    public async Task Tres_semanas_e_data_aproximada_calculam_a_data_prevista()
    {
        await using var c = await CenarioControles.IniciarAsync();

        (await c.EvoluirAsync(new { quantidade = 3, unidade = "Semanas" })).GetProperty("controle").GetProperty("dataPrevista").GetString().ShouldBe("2026-12-09");
        (await c.EvoluirAsync(new { dataAproximada = "2027-08-01" })).GetProperty("controle").GetProperty("dataPrevista").GetString().ShouldBe("2027-08-01");
    }

    [TestMethod]
    public async Task Prazo_e_data_juntos_quantidade_fora_de_1_a_60_ou_data_passada_respondem_400_em_proximoControle()
    {
        await using var c = await CenarioControles.IniciarAsync();

        foreach (var invalido in new object[]
        {
            new { quantidade = 6, unidade = "Meses", dataAproximada = "2027-08-01" },
            new { quantidade = 0, unidade = "Meses" },
            new { quantidade = 61, unidade = "Semanas" },
            new { quantidade = 2, unidade = "Anos" },
            new { dataAproximada = "2026-11-17" },
            new { },
        })
        {
            var r = await c.Base.RegistrarAsync(c.DrA, new { motivo = "x", proximoControle = invalido });
            r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await Navegador.JsonAsync(r)).GetProperty("errors").TryGetProperty("proximoControle", out _).ShouldBeTrue();
        }

        (await c.Base.ListarAsync(c.DrA)).ShouldBeEmpty();
    }

    [TestMethod]
    public async Task Sem_horarios_livres_o_controle_nasce_na_janela_e_a_sugestao_vem_vazia()
    {
        await using var c = await CenarioControles.IniciarAsync();
        (await c.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/medicos/{c.Base.MedicoAId}/agenda", new { faixas = Array.Empty<object>() }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var corpo = await c.EvoluirAsync(new { quantidade = 1, unidade = "Meses" });

        corpo.GetProperty("controle").GetProperty("status").GetString().ShouldBe("NaJanela");
        corpo.GetProperty("sugestaoAgendamento").GetArrayLength().ShouldBe(0);
    }

    [TestMethod]
    public async Task Ficha_da_recepcao_mostra_data_e_status_do_proximo_controle_sem_conteudo_clinico()
    {
        await using var c = await CenarioControles.IniciarAsync();
        await c.EvoluirAsync(new { quantidade = 6, unidade = "Meses" });
        await c.EvoluirAsync(new { quantidade = 3, unidade = "Semanas" });

        var ficha = await Navegador.JsonAsync(await c.Recepcao.GetAsync($"/api/v1/pacientes/{c.PacienteId}"));

        ficha.GetProperty("proximoControle").GetProperty("dataPrevista").GetString().ShouldBe("2026-12-09");
        ficha.GetProperty("proximoControle").GetProperty("status").GetString().ShouldBe("NaJanela");
        ficha.GetRawText().Contains("motivo").ShouldBeFalse(); // nenhum campo clínico da evolução vaza
    }

    [TestMethod]
    public async Task Ficha_sem_controle_traz_proximoControle_nulo()
    {
        await using var c = await CenarioControles.IniciarAsync();

        var ficha = await Navegador.JsonAsync(await c.Recepcao.GetAsync($"/api/v1/pacientes/{c.PacienteId}"));

        ficha.GetProperty("proximoControle").ValueKind.ShouldBe(JsonValueKind.Null);
    }
}

[TestClass]
public sealed class VinculoComTurnoTests
{
    [TestMethod]
    public async Task HU03_contatado_agendado_e_realizado_pelo_fluxo_completo()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var controleId = await c.ControleNaJanelaAsync();
        (await c.Recepcao.PostAsync($"/api/v1/controles/{controleId}/tentativas-contato", new { canal = "Telefone", resultado = "Agendou" }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await c.StatusAsync(controleId)).ShouldBe("Contatado");

        var marcado = await c.MarcarAsync("08:00");
        marcado.StatusCode.ShouldBe(HttpStatusCode.Created);
        var turnoId = (await Navegador.JsonAsync(marcado)).GetProperty("id").GetGuid();

        (await c.StatusAsync(controleId)).ShouldBe("Agendado");
        (await c.ListaTrabalhoAsync()).ShouldBeEmpty();

        await c.EvoluirAsync(null, turnoId: turnoId);
        (await c.StatusAsync(controleId)).ShouldBe("Realizado");
    }

    [TestMethod]
    public async Task Turno_cancelado_devolve_o_controle_a_NaJanela_e_a_lista_de_trabalho()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var controleId = await c.ControleNaJanelaAsync();
        var turnoId = (await Navegador.JsonAsync(await c.MarcarAsync("08:00"))).GetProperty("id").GetGuid();
        (await c.StatusAsync(controleId)).ShouldBe("Agendado");

        (await c.Recepcao.PostAsync($"/api/v1/turnos/{turnoId}/cancelar", new { })).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await c.StatusAsync(controleId)).ShouldBe("NaJanela");
        (await c.ListaTrabalhoAsync()).Single().GetProperty("controleId").GetGuid().ShouldBe(controleId);
    }

    [TestMethod]
    public async Task Controle_id_explicito_escolhe_o_controle_quando_ha_varios()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var primeiro = await c.ControleNaJanelaAsync();
        var segundo = (await c.EvoluirAsync(new { quantidade = 2, unidade = "Meses" })).GetProperty("controle").GetProperty("id").GetGuid();

        (await c.MarcarAsync("08:00", segundo)).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await c.StatusAsync(segundo)).ShouldBe("Agendado");
        (await c.StatusAsync(primeiro)).ShouldBe("NaJanela");
    }

    [TestMethod]
    public async Task Sem_controle_id_vincula_o_mais_antigo_elegivel()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var maisTarde = (await c.EvoluirAsync(new { quantidade = 2, unidade = "Meses" })).GetProperty("controle").GetProperty("id").GetGuid();
        var maisCedo = await c.ControleNaJanelaAsync();

        (await c.MarcarAsync("08:00")).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await c.StatusAsync(maisCedo)).ShouldBe("Agendado");
        (await c.StatusAsync(maisTarde)).ShouldBe("NaJanela");
    }

    [TestMethod]
    public async Task Controle_id_de_outro_paciente_ou_pendente_responde_422_e_nenhum_turno_e_criado()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var outro = await c.OutroPacienteAsync();
        var deOutro = (await c.EvoluirAsync(new { quantidade = 1, unidade = "Meses" }, pacienteId: outro)).GetProperty("controle").GetProperty("id").GetGuid();
        var pendente = (await c.EvoluirAsync(new { quantidade = 6, unidade = "Meses" })).GetProperty("controle").GetProperty("id").GetGuid();

        foreach (var invalido in new[] { deOutro, pendente, Guid.NewGuid() })
        {
            var r = await c.MarcarAsync("08:00", invalido);
            r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            (await CenarioAgenda.CodigoAsync(r)).ShouldBe("controle.nao_vinculavel");
        }

        (await Navegador.JsonAsync(await c.Admin.GetAsync($"/api/v1/turnos?data={CenarioAgenda.Segunda}"))).GetArrayLength().ShouldBe(0);
        (await c.StatusAsync(deOutro)).ShouldBe("NaJanela");
    }

    [TestMethod]
    public async Task Marcacao_sem_controle_elegivel_nao_altera_nenhum_controle()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var pendente = (await c.EvoluirAsync(new { quantidade = 6, unidade = "Meses" })).GetProperty("controle").GetProperty("id").GetGuid();

        (await c.MarcarAsync("08:00")).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await c.StatusAsync(pendente)).ShouldBe("Pendente");
    }
}

[TestClass]
public sealed class CancelamentoEConsultaTests
{
    [TestMethod]
    public async Task Cancelar_com_motivo_tira_da_lista_e_sem_motivo_responde_400()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var id = await c.ControleNaJanelaAsync();

        var semMotivo = await c.Recepcao.PostAsync($"/api/v1/controles/{id}/cancelar", new { motivo = " " });
        semMotivo.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(semMotivo)).GetProperty("errors").TryGetProperty("motivo", out _).ShouldBeTrue();

        (await c.Recepcao.PostAsync($"/api/v1/controles/{id}/cancelar", new { motivo = "Paciente mudou de cidade" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await c.StatusAsync(id)).ShouldBe("Cancelado");
        (await c.ListaTrabalhoAsync()).ShouldBeEmpty();
    }

    [TestMethod]
    public async Task Cancelar_controle_realizado_ou_ja_cancelado_responde_422()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var id = await c.ControleNaJanelaAsync();
        (await c.Admin.PostAsync($"/api/v1/controles/{id}/cancelar", new { motivo = "x" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var r = await c.Admin.PostAsync($"/api/v1/controles/{id}/cancelar", new { motivo = "y" });

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("controle.transicao_invalida");
        (await c.StatusAsync(id)).ShouldBe("Cancelado");
    }

    [TestMethod]
    public async Task Cancelar_controle_inexistente_responde_404()
    {
        await using var c = await CenarioControles.IniciarAsync();

        (await c.Admin.PostAsync($"/api/v1/controles/{Guid.NewGuid()}/cancelar", new { motivo = "x" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public async Task Consulta_filtra_por_status_medico_e_intervalo_e_ordena_por_data_prevista()
    {
        await using var c = await CenarioControles.IniciarAsync();
        await c.EvoluirAsync(new { quantidade = 6, unidade = "Meses" }); // 2027-05-18 Pendente
        await c.EvoluirAsync(new { quantidade = 12, unidade = "Meses" }); // 2027-11-18 Pendente
        await c.EvoluirAsync(new { quantidade = 1, unidade = "Meses" }); // 2026-12-18 NaJanela

        async Task<JsonElement> Consultar(string filtro) => await Navegador.JsonAsync(await c.DrA.GetAsync($"/api/v1/controles?{filtro}"));

        var pendentes = await Consultar($"status=Pendente&medicoId={c.Base.MedicoAId}");
        pendentes.GetProperty("totalItems").GetInt32().ShouldBe(2);
        pendentes.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("dataPrevista").GetString()).ShouldBe(["2027-05-18", "2027-11-18"]);
        (await Consultar($"medicoId={Guid.NewGuid()}")).GetProperty("totalItems").GetInt32().ShouldBe(0);
        (await Consultar("de=2027-05-18&ate=2027-05-18")).GetProperty("totalItems").GetInt32().ShouldBe(1);
        var pagina = await Consultar("pageSize=1&page=2");
        pagina.GetProperty("items").GetArrayLength().ShouldBe(1);
        pagina.GetProperty("totalItems").GetInt32().ShouldBe(3);
        pagina.GetProperty("items")[0].GetProperty("dataPrevista").GetString().ShouldBe("2027-05-18");
        (await c.DrA.GetAsync("/api/v1/controles?status=Inexistente")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task Consulta_nao_expoe_conteudo_clinico_e_exige_perfil_interno()
    {
        await using var c = await CenarioControles.IniciarAsync();
        await c.EvoluirAsync(new { quantidade = 6, unidade = "Meses" });

        var texto = await (await c.Recepcao.GetAsync("/api/v1/controles")).Content.ReadAsStringAsync();

        texto.ShouldNotContain("motivo\":\"Controle");
        texto.ShouldNotContain("observacoes");
        var anonimo = c.Base.Agenda.Base.Fabrica.NovoNavegador();
        (await anonimo.GetAsync("/api/v1/controles")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}

[TestClass]
public sealed class ListaDeTrabalhoTests
{
    [TestMethod]
    public async Task HU02_item_traz_contatos_do_paciente_e_marca_vencido_e_no_prazo()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var dentroDoPrazo = await c.ControleNaJanelaAsync();
        var vencido = (await c.EvoluirAsync(new { dataAproximada = "2026-11-18" })).GetProperty("controle").GetProperty("id").GetGuid();
        c.Base.Agenda.Base.Fabrica.Relogio.Advance(TimeSpan.FromDays(2)); // 2026-11-20: o controle de 11-18 vence
        (await c.Recepcao.EntrarAsync("recepcao@clinica.test", Cenario.Senha)).EnsureSuccessStatusCode(); // a sessão expirou com o relógio

        var lista = await c.ListaTrabalhoAsync();

        lista.Select(i => i.GetProperty("controleId").GetGuid()).ShouldBe([vencido, dentroDoPrazo]); // ordenados por data prevista
        lista[0].GetProperty("vencido").GetBoolean().ShouldBeTrue();
        lista[1].GetProperty("vencido").GetBoolean().ShouldBeFalse();
        lista[1].GetProperty("pacienteNome").GetString().ShouldBe("Ana Silva");
        lista[1].GetProperty("medicoNome").GetString().ShouldBe("Dr. A");
        lista[1].GetProperty("telefone").GetString().ShouldBe("11987654321");
        lista[1].GetProperty("email").GetString().ShouldBe("ana@exemplo.com");
        lista[1].GetProperty("telefoneFamiliar").ValueKind.ShouldBe(JsonValueKind.Null);
        lista.Any(i => i.TryGetProperty("motivo", out _)).ShouldBeFalse();
    }

    [TestMethod]
    public async Task Controle_pendente_nao_aparece_e_medico_recebe_403()
    {
        await using var c = await CenarioControles.IniciarAsync();
        await c.EvoluirAsync(new { quantidade = 6, unidade = "Meses" });

        (await c.ListaTrabalhoAsync()).ShouldBeEmpty();
        (await c.DrA.GetAsync("/api/v1/controles/lista-trabalho")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task HU02_tentativa_nao_atendeu_grava_funcionario_e_resultado_e_mantem_o_controle_na_lista()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var id = await c.ControleNaJanelaAsync();

        var r = await c.Recepcao.PostAsync($"/api/v1/controles/{id}/tentativas-contato", new { canal = "Telefone", resultado = "NaoAtendeu", observacao = "Caixa postal" });
        c.Base.Agenda.Base.Fabrica.Relogio.Advance(TimeSpan.FromMinutes(10));
        (await c.Recepcao.PostAsync($"/api/v1/controles/{id}/tentativas-contato", new { canal = "WhatsApp", resultado = "RetornarDepois" })).StatusCode.ShouldBe(HttpStatusCode.Created);

        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await Navegador.JsonAsync(r)).GetProperty("status").GetString().ShouldBe("Contatado");
        var lista = await c.ListaTrabalhoAsync();
        lista.Single().GetProperty("status").GetString().ShouldBe("Contatado");
        lista.Single().GetProperty("totalTentativas").GetInt32().ShouldBe(2);
        var tentativas = (await Navegador.JsonAsync(await c.Recepcao.GetAsync($"/api/v1/controles/{id}/tentativas-contato"))).EnumerateArray().ToArray();
        tentativas.Select(t => t.GetProperty("resultado").GetString()).ShouldBe(["NaoAtendeu", "RetornarDepois"]);
        tentativas[0].GetProperty("funcionarioNome").GetString().ShouldBe("Usuário Recepcao");
        tentativas[0].GetProperty("canal").GetString().ShouldBe("Telefone");
        tentativas[0].GetProperty("observacao").GetString().ShouldBe("Caixa postal");
        tentativas[0].GetProperty("realizadaEm").GetString().ShouldBe("2026-11-18T09:00:00-03:00");
        var gravadas = await c.Base.Agenda.Base.Fabrica.ComoDonoAsync(db => db.TentativasContato.CountAsync());
        gravadas.ShouldBe(2);
    }

    [TestMethod]
    public async Task Tentativa_com_canal_ou_resultado_invalido_responde_400_nos_campos()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var id = await c.ControleNaJanelaAsync();

        var r = await c.Recepcao.PostAsync($"/api/v1/controles/{id}/tentativas-contato", new { canal = "Pombo", resultado = "Talvez" });

        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var erros = (await Navegador.JsonAsync(r)).GetProperty("errors");
        erros.TryGetProperty("canal", out _).ShouldBeTrue();
        erros.TryGetProperty("resultado", out _).ShouldBeTrue();
    }

    [TestMethod]
    public async Task Tentativa_em_controle_fora_da_janela_responde_422_e_medico_recebe_403()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var pendente = (await c.EvoluirAsync(new { quantidade = 6, unidade = "Meses" })).GetProperty("controle").GetProperty("id").GetGuid();
        var corpo = new { canal = "Telefone", resultado = "Agendou" };

        var r = await c.Recepcao.PostAsync($"/api/v1/controles/{pendente}/tentativas-contato", corpo);

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("controle.transicao_invalida");
        (await c.DrA.PostAsync($"/api/v1/controles/{pendente}/tentativas-contato", corpo)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await c.Recepcao.PostAsync($"/api/v1/controles/{Guid.NewGuid()}/tentativas-contato", corpo)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
