using System.Net;
using Clinica.Api.IntegrationTests.Infra;

namespace Clinica.Api.IntegrationTests.Agenda;

/// <summary>
/// Caracterização de API-30/API-31 escrita antes da extração de <c>ValidarNovoHorarioAsync</c> (change portal-turnos, 1.2a):
/// fixa a ordem das verificações e o uso de <c>excetoId</c>. O vínculo com o controle <c>NaJanela</c> já é coberto por
/// <c>VinculoComTurnoTests</c>.
/// </summary>
[TestClass]
public sealed class CaracterizacaoTurnosTests
{
    private static async Task InativarMedicoAsync(CenarioAgenda c)
    {
        var medico = (await Navegador.JsonAsync(await c.Admin.GetAsync("/api/v1/medicos"))).EnumerateArray()
            .Single(m => m.GetProperty("id").GetGuid() == c.MedicoId);
        (await c.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/medicos/{c.MedicoId}", new
        {
            nome = "Dra. Ana",
            especialidade = "Clínica geral",
            registroProfissional = "CRM-1",
            ativo = false,
            versao = medico.GetProperty("versao").GetUInt32(),
        })).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task<uint> VersaoAsync(CenarioAgenda c, Guid id) =>
        (await Navegador.JsonAsync(await c.Admin.GetAsync($"/api/v1/turnos?data={CenarioAgenda.Segunda}")))
            .EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == id).GetProperty("versao").GetUInt32();

    [TestMethod]
    public async Task Marcar_com_medico_inativo_e_horario_ocupado_responde_medico_inativo_e_nao_409()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        await c.MarcarOkAsync(CenarioAgenda.Hora("08:00"));
        await InativarMedicoAsync(c);

        var r = await c.MarcarAsync(CenarioAgenda.Hora("08:00"));

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("turno.medico_inativo");
    }

    [TestMethod]
    public async Task Reprogramar_com_medico_inativo_e_novo_horario_ocupado_responde_medico_inativo_e_nao_409()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        var id = await c.MarcarOkAsync(CenarioAgenda.Hora("08:00"));
        await c.MarcarOkAsync(CenarioAgenda.Hora("09:00"));
        var versao = await VersaoAsync(c, id);
        await InativarMedicoAsync(c);

        var r = await c.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/turnos/{id}/reprogramar", new { inicio = CenarioAgenda.Hora("09:00"), versao });

        r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CenarioAgenda.CodigoAsync(r)).ShouldBe("turno.medico_inativo");
    }

    [TestMethod]
    public async Task Reprogramar_para_o_horario_que_o_proprio_turno_ocupa_nao_conflita_consigo_mesmo()
    {
        await using var c = await CenarioAgenda.IniciarAsync();
        var id = await c.MarcarOkAsync(CenarioAgenda.Hora("08:30"));
        var versao = await VersaoAsync(c, id);

        var r = await c.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/turnos/{id}/reprogramar", new { inicio = CenarioAgenda.Hora("08:30"), versao });

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
