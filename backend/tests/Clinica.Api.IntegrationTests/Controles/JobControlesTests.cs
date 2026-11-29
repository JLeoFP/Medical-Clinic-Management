using System.Net;
using System.Text.Json;
using Clinica.Api.Endpoints;
using Clinica.Api.IntegrationTests.Cadastros;
using Clinica.Api.IntegrationTests.Infra;
using Clinica.Domain.Auditoria;
using Clinica.Domain.Controles;
using Clinica.Infrastructure.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Clinica.Api.IntegrationTests.Controles;

[TestClass]
public sealed class JobControlesTests
{
    private static readonly DateTimeOffset Em_2027_03_17 = new(2027, 3, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Em_2027_03_18 = new(2027, 3, 18, 12, 0, 0, TimeSpan.Zero);

    private static Task<StatusControle> StatusNoBancoAsync(ApiFactory f, Guid id) =>
        f.ComoDonoAsync(db => db.Controles.Where(c => c.Id == id).Select(c => c.Status).SingleAsync());

    private static async Task<Guid> ControlePendenteAsync(CenarioControles c, int meses = 6) =>
        (await c.EvoluirAsync(new { quantidade = meses, unidade = "Meses" })).GetProperty("controle").GetProperty("id").GetGuid();

    [TestMethod]
    public async Task Controle_de_2027_05_18_entra_na_janela_em_2027_03_18_e_nao_em_2027_03_17()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var fabrica = c.Base.Agenda.Base.Fabrica;
        var id = await ControlePendenteAsync(c);
        var job = fabrica.Services.GetRequiredService<JobsEmSegundoPlano>();

        fabrica.Relogio.SetUtcNow(Em_2027_03_17);
        await job.AtualizarControlesAsync(default);
        (await StatusNoBancoAsync(fabrica, id)).ShouldBe(StatusControle.Pendente);

        fabrica.Relogio.SetUtcNow(Em_2027_03_18);
        await job.AtualizarControlesAsync(default);
        (await StatusNoBancoAsync(fabrica, id)).ShouldBe(StatusControle.NaJanela);

        (await c.Recepcao.EntrarAsync("recepcao@clinica.test", Cenario.Senha)).EnsureSuccessStatusCode(); // a sessão expirou com o salto
        (await c.ListaTrabalhoAsync()).Single().GetProperty("controleId").GetGuid().ShouldBe(id);
    }

    [TestMethod]
    public async Task Segunda_execucao_no_mesmo_dia_nao_altera_nada()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var fabrica = c.Base.Agenda.Base.Fabrica;
        await ControlePendenteAsync(c);
        var job = fabrica.Services.GetRequiredService<JobsEmSegundoPlano>();
        fabrica.Relogio.SetUtcNow(Em_2027_03_18);

        await job.AtualizarControlesAsync(default);

        (await job.AtualizarControlesAsync(default)).ShouldBe(0);
        (await fabrica.ComoDonoAsync(db => db.Auditoria.CountAsync(a => a.Entidade == "controles_futuros"))).ShouldBe(1);
    }

    [TestMethod]
    public async Task Auditoria_agregada_guarda_a_quantidade_movida_sem_usuario()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var fabrica = c.Base.Agenda.Base.Fabrica;
        for (var i = 0; i < 3; i++)
        {
            await ControlePendenteAsync(c);
        }

        fabrica.Relogio.SetUtcNow(Em_2027_03_18);
        await fabrica.Services.GetRequiredService<JobsEmSegundoPlano>().AtualizarControlesAsync(default);

        var registro = await fabrica.ComoDonoAsync(db => db.Auditoria
            .Where(a => a.Entidade == "controles_futuros" && a.Acao == AcaoAuditoria.Alteracao && a.UsuarioId == null).SingleAsync());
        JsonDocument.Parse(registro.DadosDepois!).RootElement.GetProperty("movidos").GetInt32().ShouldBe(3);
    }

    [TestMethod]
    public async Task Janela_alterada_pelo_administrador_vale_na_proxima_execucao()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var fabrica = c.Base.Agenda.Base.Fabrica;
        var id = await ControlePendenteAsync(c); // 2027-05-18, hoje 2026-11-18: faltam 6 meses
        var job = fabrica.Services.GetRequiredService<JobsEmSegundoPlano>();
        await job.AtualizarControlesAsync(default);
        (await StatusNoBancoAsync(fabrica, id)).ShouldBe(StatusControle.Pendente);

        (await c.Admin.EnviarAsync(HttpMethod.Put, "/api/v1/parametros", new
        {
            janelaAgendaMeses = 6,
            descontoDinheiroPercentual = 10,
            antecedenciaCancelamentoHoras = 24,
        })).StatusCode.ShouldBe(HttpStatusCode.OK);
        await job.AtualizarControlesAsync(default);

        (await StatusNoBancoAsync(fabrica, id)).ShouldBe(StatusControle.NaJanela);
    }

    [TestMethod]
    public async Task Reinicio_da_api_depois_de_dias_parada_atualiza_na_inicializacao()
    {
        await using var c = await CenarioControles.IniciarAsync();
        var fabricaAntes = c.Base.Agenda.Base.Fabrica;
        var id = await ControlePendenteAsync(c);

        await using var depois = new ApiFactory(fabricaAntes.Banco);
        depois.Relogio.SetUtcNow(Em_2027_03_18);
        using var cliente = depois.CreateClient(); // sobe o host; o job roda na inicialização

        for (var i = 0; i < 100 && await StatusNoBancoAsync(depois, id) != StatusControle.NaJanela; i++)
        {
            await Task.Delay(100);
        }

        (await StatusNoBancoAsync(depois, id)).ShouldBe(StatusControle.NaJanela);
    }

    [TestMethod]
    public async Task Falha_transitoria_registra_erro_mantem_a_api_de_pe_e_tenta_de_novo_na_hora_seguinte()
    {
        var banco = await Ambiente.NovoBancoVazioAsync(); // sem esquema: o job falha
        await using var fabrica = new ApiFactory(banco, usarPapelRestrito: false);
        using var cliente = fabrica.CreateClient();
        var job = fabrica.Services.GetRequiredService<JobsEmSegundoPlano>();

        var espera = await job.ExecutarCicloAsync(default);

        espera.ShouldBe(TimeSpan.FromHours(1));
        fabrica.Logs.Linhas.ShouldContain(l => l.Contains("Job em segundo plano falhou"));
        (await cliente.GetAsync("/health")).IsSuccessStatusCode.ShouldBeTrue();

        await fabrica.ComoDonoAsync(async db => { await db.Database.MigrateAsync(); return 0; });
        (await job.ExecutarCicloAsync(default)).ShouldBe(TimeSpan.FromHours(15) + TimeSpan.FromMinutes(5)); // 09:00 local → 00:05 do dia seguinte
    }

    [TestMethod]
    public async Task Endpoint_de_relogio_so_existe_em_Development()
    {
        var banco = await Ambiente.NovoBancoAsync();
        await using var testing = new ApiFactory(banco);
        var nav = testing.NovoNavegador();
        (await nav.GetAsync("/api/v1/auth/sessao")).Dispose();

        (await nav.PostAsync("/api/v1/dev/relogio", new { avancarDias = 1 })).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await using var dev = new ApiFactory(banco, ambiente: "Development")
        {
            Servicos = s =>
            {
                s.RemoveAll<TimeProvider>(); // o ApiFactory troca o relógio por um falso; aqui usamos o deslocável da própria API
                s.AddSingleton<TimeProvider>(sp => sp.GetRequiredService<RelogioDeslocavel>());
            },
        };
        var navDev = dev.NovoNavegador();
        (await navDev.GetAsync("/api/v1/auth/sessao")).Dispose();

        var r = await navDev.PostAsync("/api/v1/dev/relogio", new { definirPara = "2027-03-18T12:00:00Z" });

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Navegador.JsonAsync(r)).GetProperty("agora").GetDateTimeOffset().ShouldBeInRange(Em_2027_03_18, Em_2027_03_18.AddMinutes(1));
        (await navDev.PostAsync("/api/v1/dev/relogio", new { })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
