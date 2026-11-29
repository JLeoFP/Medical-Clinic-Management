using System.Net;
using System.Text.Json;
using Clinica.Api.IntegrationTests.Agenda;
using Clinica.Api.IntegrationTests.Cadastros;
using Clinica.Api.IntegrationTests.Infra;
using Clinica.Domain.Auditoria;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.IntegrationTests.Prontuario;

/// <summary>Cenário do prontuário: dois médicos com login (Dr. A e Dr. B), um paciente, uma agenda de segunda e usuários de outros perfis.</summary>
public sealed class CenarioProntuario : IAsyncDisposable
{
    public required CenarioAgenda Agenda { get; init; }

    public required Navegador DrA { get; init; }

    public required Guid MedicoAId { get; init; }

    public required Navegador DrB { get; init; }

    public Guid PacienteId => Agenda.PacienteId;

    public string Rota => $"/api/v1/pacientes/{PacienteId}/evolucoes";

    public static async Task<CenarioProntuario> IniciarAsync()
    {
        var agenda = await CenarioAgenda.IniciarAsync();
        var (a, idA) = await CriarMedicoComLoginAsync(agenda, "dra", "Dr. A", "CRM-A");
        var (b, _) = await CriarMedicoComLoginAsync(agenda, "drb", "Dr. B", "CRM-B");
        return new CenarioProntuario { Agenda = agenda, DrA = a, MedicoAId = idA, DrB = b };
    }

    private static async Task<(Navegador Nav, Guid MedicoId)> CriarMedicoComLoginAsync(CenarioAgenda agenda, string prefixo, string nome, string crm)
    {
        var email = $"{prefixo}@clinica.test";
        var usuarioId = await agenda.Base.CriarUsuarioAsync("Medico", email);
        var r = await agenda.Admin.PostAsync("/api/v1/medicos", new { usuarioId, nome, especialidade = "Clínica geral", registroProfissional = crm });
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        var medicoId = (await Navegador.JsonAsync(r)).GetProperty("id").GetGuid();
        (await agenda.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/medicos/{medicoId}/agenda", new
        {
            faixas = new[] { new { diaSemana = 1, horaInicio = "08:00:00", horaFim = "10:00:00", duracaoTurnoMin = 30 } },
        })).StatusCode.ShouldBe(HttpStatusCode.OK);
        var nav = agenda.Base.Fabrica.NovoNavegador();
        (await nav.EntrarAsync(email, Cenario.Senha)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return (nav, medicoId);
    }

    public Task<HttpResponseMessage> RegistrarAsync(Navegador como, object corpo, Guid? pacienteId = null) =>
        como.PostAsync(pacienteId is null ? Rota : $"/api/v1/pacientes/{pacienteId}/evolucoes", corpo);

    public async Task<Guid> RegistrarOkAsync(Navegador como, string motivo, string? observacoes = null)
    {
        var r = await RegistrarAsync(como, new { motivo, observacoes });
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await Navegador.JsonAsync(r)).GetProperty("id").GetGuid();
    }

    public async Task<JsonElement[]> ListarAsync(Navegador como) =>
        [.. (await Navegador.JsonAsync(await como.GetAsync(Rota))).EnumerateArray()];

    public async Task<Guid> MarcarComoAsync(Guid medicoId, string hora)
    {
        var r = await Agenda.MarcarAsync(CenarioAgenda.Hora(hora), medicoId: medicoId);
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await Navegador.JsonAsync(r)).GetProperty("id").GetGuid();
    }

    public async Task<string> StatusDoTurnoAsync(Guid medicoId) =>
        (await Navegador.JsonAsync(await Agenda.Admin.GetAsync($"/api/v1/turnos?data={CenarioAgenda.Segunda}&medicoId={medicoId}")))
            .EnumerateArray().Single().GetProperty("status").GetString()!;

    public async ValueTask DisposeAsync() => await Agenda.DisposeAsync();
}

[TestClass]
public sealed class RegistroDeEvolucaoTests
{
    [TestMethod]
    public async Task Evolucao_simples_devolve_201_e_entra_na_historia_com_o_controle_criado()
    {
        await using var c = await CenarioProntuario.IniciarAsync();

        var r = await c.RegistrarAsync(c.DrA, new
        {
            motivo = "Controle de hipertensão",
            observacoes = "PA 130x85",
            medicamentos = "Losartana 50 mg",
            indicacoes = "Dieta",
            proximoControle = new { quantidade = 6, unidade = "Meses" },
        });

        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        var corpo = await Navegador.JsonAsync(r);
        corpo.GetProperty("controle").GetProperty("dataPrevista").GetString().ShouldBe("2027-05-18");
        corpo.GetProperty("sugestaoAgendamento").ValueKind.ShouldBe(JsonValueKind.Null);
        var lista = await c.ListarAsync(c.DrA);
        lista.Length.ShouldBe(1);
        lista[0].GetProperty("motivo").GetString().ShouldBe("Controle de hipertensão");
        lista[0].GetProperty("medicoNome").GetString().ShouldBe("Dr. A");
        lista[0].GetProperty("medicoId").GetGuid().ShouldBe(c.MedicoAId);
    }

    [TestMethod]
    public async Task Evolucao_vinculada_marca_o_turno_atendido_e_recusa_uma_segunda_evolucao()
    {
        await using var c = await CenarioProntuario.IniciarAsync();
        var turnoId = await c.MarcarComoAsync(c.MedicoAId, "08:00");

        (await c.RegistrarAsync(c.DrA, new { turnoId, motivo = "Consulta" })).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await c.StatusDoTurnoAsync(c.MedicoAId)).ShouldBe("Atendido");
        var segunda = await c.RegistrarAsync(c.DrA, new { turnoId, motivo = "Outra" });
        segunda.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CenarioAgenda.CodigoAsync(segunda)).ShouldBe("evolucao.turno_invalido");
        (await c.ListarAsync(c.DrA)).Length.ShouldBe(1);
    }

    [TestMethod]
    public async Task Turno_de_outro_medico_ou_inexistente_da_422_e_nada_e_gravado()
    {
        await using var c = await CenarioProntuario.IniciarAsync();
        var turnoDeA = await c.MarcarComoAsync(c.MedicoAId, "08:00");

        var outroMedico = await c.RegistrarAsync(c.DrB, new { turnoId = turnoDeA, motivo = "x" });
        var inexistente = await c.RegistrarAsync(c.DrA, new { turnoId = Guid.NewGuid(), motivo = "x" });

        foreach (var r in new[] { outroMedico, inexistente })
        {
            r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            (await CenarioAgenda.CodigoAsync(r)).ShouldBe("evolucao.turno_invalido");
        }

        (await c.ListarAsync(c.DrA)).ShouldBeEmpty();
        (await c.StatusDoTurnoAsync(c.MedicoAId)).ShouldBe("Agendado");
    }

    [TestMethod]
    public async Task Duas_evolucoes_simultaneas_para_o_mesmo_turno_gravam_apenas_uma()
    {
        await using var c = await CenarioProntuario.IniciarAsync();
        var turnoId = await c.MarcarComoAsync(c.MedicoAId, "08:00");

        var respostas = await Task.WhenAll(
            c.RegistrarAsync(c.DrA, new { turnoId, motivo = "Primeira" }),
            c.RegistrarAsync(c.DrA, new { turnoId, motivo = "Segunda" }));

        respostas.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        var perdedora = respostas.Single(r => r.StatusCode != HttpStatusCode.Created);
        // A concorrência otimista do turno (xmin) vence antes do índice único de turno_id, que fica como defesa final.
        perdedora.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CenarioAgenda.CodigoAsync(perdedora)).ShouldBe("concorrencia.conflito");
        (await c.ListarAsync(c.DrA)).Length.ShouldBe(1);
        (await c.StatusDoTurnoAsync(c.MedicoAId)).ShouldBe("Atendido");
    }

    [TestMethod]
    public async Task Turno_de_outro_paciente_da_422()
    {
        await using var c = await CenarioProntuario.IniciarAsync();
        var turno = await c.MarcarComoAsync(c.MedicoAId, "08:00");
        var outro = await Navegador.JsonAsync(await c.Agenda.Admin.PostAsync("/api/v1/pacientes", new
        {
            nome = "Beto",
            sobrenome = "Souza",
            sexo = "Homem",
            dataNascimento = "1980-01-01",
            cpf = "52998224725",
            email = "beto@exemplo.com",
            telefone = "11911112222",
            bairro = "Centro",
            logradouro = "Rua B",
            numero = "2",
        }));

        var r = await c.RegistrarAsync(c.DrA, new { turnoId = turno, motivo = "x" }, outro.GetProperty("id").GetGuid());

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("evolucao.turno_invalido");
    }

    [TestMethod]
    public async Task Motivo_vazio_da_400_com_erro_no_campo()
    {
        await using var c = await CenarioProntuario.IniciarAsync();

        var r = await c.RegistrarAsync(c.DrA, new { motivo = "  ", observacoes = "algo" });

        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(r)).GetProperty("errors").TryGetProperty("motivo", out _).ShouldBeTrue();
    }

    [TestMethod]
    public async Task Medico_sem_cadastro_de_medico_da_422()
    {
        await using var c = await CenarioProntuario.IniciarAsync();
        await c.Agenda.Base.CriarUsuarioAsync("Medico", "semcadastro@clinica.test");
        var semCadastro = c.Agenda.Base.Fabrica.NovoNavegador();
        (await semCadastro.EntrarAsync("semcadastro@clinica.test", Cenario.Senha)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var r = await c.RegistrarAsync(semCadastro, new { motivo = "x" });

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("medico.nao_cadastrado");
    }

    [TestMethod]
    public async Task Sessao_do_medico_traz_o_medicoId_para_o_inicio_da_SPA()
    {
        await using var c = await CenarioProntuario.IniciarAsync();

        var sessao = await Navegador.JsonAsync(await c.DrA.GetAsync("/api/v1/auth/sessao"));

        sessao.GetProperty("medicoId").GetGuid().ShouldBe(c.MedicoAId);
    }

    [TestMethod]
    public async Task Paciente_inexistente_da_404()
    {
        await using var c = await CenarioProntuario.IniciarAsync();

        (await c.RegistrarAsync(c.DrA, new { motivo = "x" }, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}

[TestClass]
public sealed class LeituraDaHistoriaTests
{
    [TestMethod]
    public async Task Dr_B_le_em_ordem_cronologica_o_que_o_Dr_A_registrou_com_o_autor()
    {
        await using var c = await CenarioProntuario.IniciarAsync();
        await c.RegistrarOkAsync(c.DrA, "Primeira consulta");
        c.Agenda.Base.Fabrica.Relogio.Advance(TimeSpan.FromMinutes(5));
        await c.RegistrarOkAsync(c.DrB, "Retorno");

        var lista = await c.ListarAsync(c.DrB);

        lista.Select(e => e.GetProperty("motivo").GetString()).ShouldBe(["Primeira consulta", "Retorno"]);
        lista.Select(e => e.GetProperty("medicoNome").GetString()).ShouldBe(["Dr. A", "Dr. B"]);
    }

    [TestMethod]
    public async Task Paciente_sem_evolucoes_devolve_200_com_lista_vazia()
    {
        await using var c = await CenarioProntuario.IniciarAsync();

        var r = await c.DrA.GetAsync(c.Rota);

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Navegador.JsonAsync(r)).GetArrayLength().ShouldBe(0);
    }

    [TestMethod]
    public async Task Leitura_gera_registro_de_auditoria_com_usuario_e_paciente()
    {
        await using var c = await CenarioProntuario.IniciarAsync();

        (await c.DrA.GetAsync(c.Rota)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var leituras = await c.Agenda.Base.Fabrica.ComoDonoAsync(db =>
            db.Auditoria.Where(a => a.Acao == AcaoAuditoria.Leitura && a.Entidade == "Evolucao").ToListAsync());
        var leitura = leituras.Single();
        leitura.PacienteId.ShouldBe(c.PacienteId);
        leitura.UsuarioId.ShouldNotBeNull();
        leitura.Perfil.ShouldBe("Medico");
    }
}

[TestClass]
public sealed class CorrecaoDeEvolucaoTests
{
    [TestMethod]
    public async Task Correcao_e_auditada_com_antes_e_depois_apenas_das_colunas_alteradas()
    {
        await using var c = await CenarioProntuario.IniciarAsync();
        var id = await c.RegistrarOkAsync(c.DrA, "Consulta", "obs original");
        var versao = (await c.ListarAsync(c.DrA)).Single().GetProperty("versao").GetUInt32();

        var r = await c.DrA.EnviarAsync(HttpMethod.Put, $"/api/v1/evolucoes/{id}", new { motivo = "Consulta", observacoes = "obs corrigida", versao });

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.ListarAsync(c.DrA)).Single().GetProperty("observacoes").GetString().ShouldBe("obs corrigida");
        var alteracao = (await c.Agenda.Base.Fabrica.ComoDonoAsync(db =>
            db.Auditoria.Where(a => a.Acao == AcaoAuditoria.Alteracao && a.Entidade == "Evolucao" && a.EntidadeId == id).ToListAsync())).Single();
        using var antes = JsonDocument.Parse(alteracao.DadosAntes!);
        using var depois = JsonDocument.Parse(alteracao.DadosDepois!);
        antes.RootElement.GetProperty("observacoes").GetString().ShouldBe("obs original");
        depois.RootElement.GetProperty("observacoes").GetString().ShouldBe("obs corrigida");
        antes.RootElement.TryGetProperty("motivo", out _).ShouldBeFalse();
    }

    [TestMethod]
    public async Task Versao_desatualizada_da_409_motivo_vazio_da_400_e_evolucao_inexistente_da_404()
    {
        await using var c = await CenarioProntuario.IniciarAsync();
        var id = await c.RegistrarOkAsync(c.DrA, "Consulta");
        var versao = (await c.ListarAsync(c.DrA)).Single().GetProperty("versao").GetUInt32();
        (await c.DrA.EnviarAsync(HttpMethod.Put, $"/api/v1/evolucoes/{id}", new { motivo = "Ajuste", versao })).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await c.DrA.EnviarAsync(HttpMethod.Put, $"/api/v1/evolucoes/{id}", new { motivo = "Outro", versao })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await c.DrA.EnviarAsync(HttpMethod.Put, $"/api/v1/evolucoes/{id}", new { motivo = "", versao })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await c.DrA.EnviarAsync(HttpMethod.Put, $"/api/v1/evolucoes/{Guid.NewGuid()}", new { motivo = "x", versao = 1 })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public async Task Somente_o_autor_corrige_a_evolucao_e_a_de_outro_medico_fica_intacta()
    {
        await using var c = await CenarioProntuario.IniciarAsync();
        var id = await c.RegistrarOkAsync(c.DrA, "Consulta", "obs do Dr. A");
        var versao = (await c.ListarAsync(c.DrA)).Single().GetProperty("versao").GetUInt32();

        var r = await c.DrB.EnviarAsync(HttpMethod.Put, $"/api/v1/evolucoes/{id}", new { motivo = "Adulterado", observacoes = "obs do Dr. B", versao });

        r.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("evolucao.somente_autor");
        var atual = (await c.ListarAsync(c.DrB)).Single();
        atual.GetProperty("motivo").GetString().ShouldBe("Consulta");
        atual.GetProperty("observacoes").GetString().ShouldBe("obs do Dr. A");
        (await c.Agenda.Base.Fabrica.ComoDonoAsync(db =>
            db.Auditoria.CountAsync(a => a.Acao == AcaoAuditoria.Alteracao && a.Entidade == "Evolucao"))).ShouldBe(0);
        (await c.DrA.EnviarAsync(HttpMethod.Put, $"/api/v1/evolucoes/{id}", new { motivo = "Consulta", observacoes = "corrigida pelo autor", versao }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task Medico_sem_cadastro_nao_corrige_e_recebe_422()
    {
        await using var c = await CenarioProntuario.IniciarAsync();
        var id = await c.RegistrarOkAsync(c.DrA, "Consulta");
        await c.Agenda.Base.CriarUsuarioAsync("Medico", "semcadastro2@clinica.test");
        var semCadastro = c.Agenda.Base.Fabrica.NovoNavegador();
        (await semCadastro.EntrarAsync("semcadastro2@clinica.test", Cenario.Senha)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var r = await semCadastro.EnviarAsync(HttpMethod.Put, $"/api/v1/evolucoes/{id}", new { motivo = "x", versao = 1 });

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("medico.nao_cadastrado");
    }

    [TestMethod]
    public async Task Nao_existe_rota_de_exclusao()
    {
        await using var c = await CenarioProntuario.IniciarAsync();
        var id = await c.RegistrarOkAsync(c.DrA, "Consulta");

        foreach (var url in new[] { $"/api/v1/evolucoes/{id}", c.Rota, $"{c.Rota}/{id}" })
        {
            var r = await c.DrA.EnviarAsync(HttpMethod.Delete, url);
            r.StatusCode.ShouldBeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
        }

        (await c.ListarAsync(c.DrA)).Length.ShouldBe(1);
    }
}

[TestClass]
public sealed class AcessoAoConteudoClinicoTests
{
    [TestMethod]
    [DataRow("Administrador")]
    [DataRow("Recepcao")]
    [DataRow("Paciente")]
    public async Task Perfis_sem_acesso_clinico_recebem_403_em_leitura_registro_e_correcao(string perfil)
    {
        await using var c = await CenarioProntuario.IniciarAsync();
        var id = await c.RegistrarOkAsync(c.DrA, "Consulta");
        var nav = perfil == "Administrador" ? c.Agenda.Admin : await c.Agenda.Base.EntrarComoAsync(perfil);

        (await nav.GetAsync(c.Rota)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await c.RegistrarAsync(nav, new { motivo = "x" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await nav.EnviarAsync(HttpMethod.Put, $"/api/v1/evolucoes/{id}", new { motivo = "x", versao = 1 })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task Sem_login_recebe_401()
    {
        await using var c = await CenarioProntuario.IniciarAsync();

        (await c.Agenda.Base.Fabrica.NovoNavegador().GetAsync(c.Rota)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task Respostas_de_outros_modulos_e_logs_nao_expoem_conteudo_clinico()
    {
        await using var c = await CenarioProntuario.IniciarAsync();
        const string Segredo = "SEGREDO-CLINICO-7731";
        var turnoId = await c.MarcarComoAsync(c.MedicoAId, "08:00");
        (await c.RegistrarAsync(c.DrA, new { turnoId, motivo = Segredo, observacoes = Segredo, medicamentos = Segredo, indicacoes = Segredo }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        var recepcao = await c.Agenda.Base.EntrarComoAsync("Recepcao");

        var respostas = new[]
        {
            await (await recepcao.GetAsync($"/api/v1/pacientes/{c.PacienteId}")).Content.ReadAsStringAsync(),
            await (await recepcao.GetAsync("/api/v1/pacientes?busca=Ana")).Content.ReadAsStringAsync(),
            await (await recepcao.GetAsync($"/api/v1/turnos?data={CenarioAgenda.Segunda}")).Content.ReadAsStringAsync(),
        };

        foreach (var corpo in respostas)
        {
            corpo.ShouldNotContain(Segredo);
            foreach (var campo in new[] { "\"motivo\"", "\"observacoes\"", "\"medicamentos\"", "\"indicacoes\"", "evolucao" })
            {
                corpo.ShouldNotContain(campo, Case.Insensitive);
            }
        }

        c.Agenda.Base.Fabrica.Logs.Linhas.ShouldNotContain(l => l.Contains(Segredo));
    }
}
