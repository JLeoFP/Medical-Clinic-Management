using System.Net;
using System.Text.Json;
using Clinica.Api.IntegrationTests.Infra;
using Clinica.Domain.Controles;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.IntegrationTests.Controles;

/// <summary>API-22: indicadores dos controles futuros.</summary>
[TestClass]
public sealed class IndicadoresControlesTests
{
    private static async Task<Guid> CriarAsync(CenarioControles c, string data) =>
        (await c.EvoluirAsync(new { dataAproximada = data })).GetProperty("controle").GetProperty("id").GetGuid();

    private static Task<int> AlterarAsync(CenarioControles c, Guid id, Action<ControleFuturo> acao) =>
        c.Base.Agenda.Base.Fabrica.ComoDonoAsync(async db =>
        {
            acao(await db.Controles.SingleAsync(x => x.Id == id));
            return await db.SaveChangesAsync();
        });

    private static async Task<(int, int, int, int)> ConsultarAsync(CenarioControles c)
    {
        var r = await Navegador.JsonAsync(await c.Recepcao.GetAsync("/api/v1/controles/indicadores"));
        return (r.GetProperty("naJanela").GetInt32(), r.GetProperty("contatados").GetInt32(), r.GetProperty("agendados").GetInt32(), r.GetProperty("vencidosSemTurno").GetInt32());
    }

    [TestMethod]
    public async Task Conta_por_situacao_e_vencidos_sem_turno_ignorando_pendente_e_cancelado()
    {
        await using var c = await CenarioControles.IniciarAsync();
        _ = await CriarAsync(c, "2026-11-18"); // NaJanela vencido (hoje será 2026-11-20)
        var vencidoContatado = await CriarAsync(c, "2026-11-18");
        _ = await CriarAsync(c, "2026-11-20"); // data prevista igual a hoje: não é vencido
        _ = await CriarAsync(c, "2026-12-01"); // NaJanela no prazo
        var contatado = await CriarAsync(c, "2026-12-01");
        for (var i = 0; i < 4; i++) // 4 agendados: um turno para cada controle
        {
            var controle = await CriarAsync(c, "2026-12-01");
            (await c.MarcarAsync(new[] { "08:00", "08:30", "09:00", "09:30" }[i], controle)).StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        for (var i = 0; i < 5; i++)
        {
            _ = await CriarAsync(c, "2027-12-01"); // Pendente
        }

        var cancelado = await CriarAsync(c, "2026-12-02");
        await AlterarAsync(c, vencidoContatado, x => x.RegistrarContato());
        await AlterarAsync(c, contatado, x => x.RegistrarContato());
        await AlterarAsync(c, cancelado, x => x.Cancelar("Desistiu"));
        c.Base.Agenda.Base.Fabrica.Relogio.Advance(TimeSpan.FromDays(2)); // 2026-11-20
        (await c.Recepcao.EntrarAsync("recepcao@clinica.test", Cadastros.Cenario.Senha)).EnsureSuccessStatusCode();

        (await ConsultarAsync(c)).ShouldBe((3, 2, 4, 2));
    }

    [TestMethod]
    public async Task Sem_controles_devolve_zeros()
    {
        await using var c = await CenarioControles.IniciarAsync();

        (await ConsultarAsync(c)).ShouldBe((0, 0, 0, 0));
    }

    [TestMethod]
    public async Task Administrador_acessa_medico_recusado_e_anonimo_nao_autenticado()
    {
        await using var c = await CenarioControles.IniciarAsync();

        (await c.Admin.GetAsync("/api/v1/controles/indicadores")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.DrA.GetAsync("/api/v1/controles/indicadores")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await c.Base.Agenda.Base.Fabrica.NovoNavegador().GetAsync("/api/v1/controles/indicadores")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
