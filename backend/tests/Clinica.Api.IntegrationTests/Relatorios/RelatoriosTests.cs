using System.Net;
using System.Text.Json;
using Clinica.Api.IntegrationTests.Agenda;
using Clinica.Api.IntegrationTests.Cobrancas;
using Clinica.Api.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.IntegrationTests.Relatorios;

/// <summary>Cenário do relatório: o de cobrança (relógio em 2026-11-18 09:00 local) com Admin e uma segunda paciente.</summary>
public sealed class CenarioRelatorio : IAsyncDisposable
{
    public required CenarioCobranca Cobranca { get; init; }

    public Navegador Admin => Cobranca.Agenda.Admin;

    public Guid MedicoA => Cobranca.Prontuario.MedicoAId;

    /// <summary>Médico criado pelo cenário de agenda (não é o Dr. A).</summary>
    public Guid MedicoOutro => Cobranca.Agenda.MedicoId;

    public static async Task<CenarioRelatorio> IniciarAsync() => new() { Cobranca = await CenarioCobranca.IniciarAsync() };

    /// <summary>Marca um turno de segunda-feira para a paciente e o médico informados.</summary>
    public async Task<Guid> TurnoAsync(Guid pacienteId, Guid medicoId, string hora, string data = CenarioAgenda.Segunda)
    {
        var r = await Cobranca.Recepcao.PostAsync("/api/v1/turnos", new
        {
            pacienteId,
            medicoId,
            tipoAtendimentoId = Cobranca.Agenda.TipoId,
            inicio = CenarioAgenda.Hora(hora, data),
        });
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await Navegador.JsonAsync(r)).GetProperty("id").GetGuid();
    }

    public async Task<Guid> OutraPacienteAsync()
    {
        var r = await Admin.PostAsync("/api/v1/pacientes", Dados.Paciente(Dados.Cpf(111222333), "beto@exemplo.com", "Beto", "Souza"));
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await Navegador.JsonAsync(r)).GetProperty("id").GetGuid();
    }

    public Task<int> MarcarStatusAsync(Guid turnoId, string status) =>
        Cobranca.Fabrica.ComoDonoAsync(db => db.Database.ExecuteSqlAsync($"update clinica.turnos set status={status} where id={turnoId}"));

    /// <summary>Move o relógio e renova as sessões da Recepção e do Administrador (expiram em 30 min).</summary>
    public async Task MoverRelogioAsync(DateTimeOffset utc)
    {
        await Cobranca.DefinirRelogioAsync(utc);
        (await Admin.EntrarAsync(ApiFactory.EmailAdmin, ApiFactory.SenhaAdmin)).EnsureSuccessStatusCode();
    }

    public Task<HttpResponseMessage> ConsultarAsync(string query, Navegador? como = null) =>
        (como ?? Admin).GetAsync($"/api/v1/relatorios/faturamento?{query}");

    public async Task<JsonElement> ConsultarOkAsync(string query)
    {
        var r = await ConsultarAsync(query);
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await Navegador.JsonAsync(r);
    }

    public static JsonElement[] Linhas(JsonElement r) => [.. r.GetProperty("linhas").EnumerateArray()];

    public static decimal Dec(JsonElement e, string prop) => e.GetProperty(prop).GetDecimal();

    public static (decimal, decimal, decimal, int, int, int) Valores(JsonElement e) =>
        (Dec(e, "cobrado"), Dec(e, "estornos"), Dec(e, "faturamento"), e.GetProperty("quantidadeCobrancas").GetInt32(), e.GetProperty("atendimentos").GetInt32(),
            e.GetProperty("pacientesAtendidos").GetInt32());

    public async ValueTask DisposeAsync() => await Cobranca.DisposeAsync();
}

[TestClass]
public sealed class RelatorioFaturamentoTests
{
    [TestMethod]
    public async Task Agrupamento_diario_tem_uma_linha_por_dia_com_zeros_e_faturamento_do_dia_de_380()
    {
        await using var c = await CenarioRelatorio.IniciarAsync();
        await c.Cobranca.CobrarOkAsync(await c.Cobranca.MarcarAsync("08:00"), "Debito"); // 200,00
        await c.Cobranca.CobrarOkAsync(await c.Cobranca.Prontuario.MarcarComoAsync(c.MedicoOutro, "08:00"), "Dinheiro"); // 180,00

        var r = await c.ConsultarOkAsync("de=2026-11-17&ate=2026-11-19&agrupamento=dia");

        var linhas = CenarioRelatorio.Linhas(r);
        linhas.Select(l => l.GetProperty("periodo").GetString()).ShouldBe(["2026-11-17", "2026-11-18", "2026-11-19"]);
        CenarioRelatorio.Valores(linhas[0]).ShouldBe((0m, 0m, 0m, 0, 0, 0));
        CenarioRelatorio.Valores(linhas[1]).ShouldBe((380m, 0m, 380m, 2, 0, 0));
        CenarioRelatorio.Valores(r.GetProperty("totais")).ShouldBe((380m, 0m, 380m, 2, 0, 0));
        r.GetProperty("agrupamento").GetString().ShouldBe("dia");
    }

    [TestMethod]
    public async Task Agrupamento_semanal_e_mensal_somam_dentro_do_intervalo_pedido()
    {
        await using var c = await CenarioRelatorio.IniciarAsync();
        await c.Cobranca.CobrarOkAsync(await c.Cobranca.MarcarAsync("08:00"), "Debito"); // 2026-11-18 (quarta), 200,00
        var segundo = await c.Cobranca.MarcarAsync("08:30");
        await c.MoverRelogioAsync(new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero)); // terça
        await c.Cobranca.CobrarOkAsync(segundo, "Debito"); // 2026-12-01, 200,00

        var semanas = CenarioRelatorio.Linhas(await c.ConsultarOkAsync("de=2026-11-17&ate=2026-12-06&agrupamento=semana"));
        var meses = CenarioRelatorio.Linhas(await c.ConsultarOkAsync("de=2026-11-19&ate=2026-12-31&agrupamento=mes"));

        semanas.Select(l => l.GetProperty("periodo").GetString()).ShouldBe(["2026-11-16", "2026-11-23", "2026-11-30"]);
        semanas.Select(l => CenarioRelatorio.Dec(l, "cobrado")).ShouldBe([200m, 0m, 200m]);
        meses.Select(l => l.GetProperty("periodo").GetString()).ShouldBe(["2026-11-01", "2026-12-01"]);
        meses.Select(l => CenarioRelatorio.Dec(l, "cobrado")).ShouldBe([0m, 200m]); // a de 2026-11-18 fica fora do intervalo pedido
    }

    [TestMethod]
    public async Task Estorno_em_outro_dia_desconta_no_dia_do_estorno()
    {
        await using var c = await CenarioRelatorio.IniciarAsync();
        var id = (await c.Cobranca.CobrarOkAsync(await c.Cobranca.MarcarAsync("08:00"), "Debito")).GetProperty("id").GetGuid();
        await c.MoverRelogioAsync(new DateTimeOffset(2026, 11, 19, 15, 0, 0, TimeSpan.Zero));
        (await c.Cobranca.EstornarAsync(id)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var r = await c.ConsultarOkAsync("de=2026-11-18&ate=2026-11-19&agrupamento=dia");

        var linhas = CenarioRelatorio.Linhas(r);
        CenarioRelatorio.Valores(linhas[0]).ShouldBe((200m, 0m, 200m, 1, 0, 0)); // continua cobrado no dia do registro
        CenarioRelatorio.Valores(linhas[1]).ShouldBe((0m, 200m, -200m, 0, 0, 0));
        CenarioRelatorio.Valores(r.GetProperty("totais")).ShouldBe((200m, 200m, 0m, 1, 0, 0));
    }

    [TestMethod]
    public async Task Faturamento_do_dia_fechado_coincide_com_o_total_geral_do_caixa()
    {
        await using var c = await CenarioRelatorio.IniciarAsync();
        await c.Cobranca.CobrarOkAsync(await c.Cobranca.MarcarAsync("08:00"), "Dinheiro");
        await c.Cobranca.CobrarOkAsync(await c.Cobranca.MarcarAsync("08:30"), "Credito");
        var fechamento = await c.Cobranca.FecharOkAsync();

        var linha = CenarioRelatorio.Linhas(await c.ConsultarOkAsync("de=2026-11-18&ate=2026-11-18&agrupamento=dia")).Single();

        CenarioRelatorio.Dec(linha, "faturamento").ShouldBe(CenarioCobranca.Dec(fechamento, "totalGeral"));
        linha.GetProperty("quantidadeCobrancas").GetInt32().ShouldBe(fechamento.GetProperty("quantidadeCobrancas").GetInt32());
    }

    [TestMethod]
    public async Task Cobranca_as_23h30_locais_entra_no_dia_local_e_nao_no_dia_utc()
    {
        await using var c = await CenarioRelatorio.IniciarAsync();
        var turno = await c.Cobranca.MarcarAsync("08:00");
        await c.MoverRelogioAsync(new DateTimeOffset(2026, 11, 19, 2, 30, 0, TimeSpan.Zero)); // 2026-11-18 23:30 em São Paulo
        await c.Cobranca.CobrarOkAsync(turno, "Debito");

        var linhas = CenarioRelatorio.Linhas(await c.ConsultarOkAsync("de=2026-11-18&ate=2026-11-19&agrupamento=dia"));

        linhas.Select(l => CenarioRelatorio.Dec(l, "cobrado")).ShouldBe([200m, 0m]);
    }

    [TestMethod]
    public async Task Filtros_por_medico_e_por_tipo_restringem_cobrancas_e_atendimentos()
    {
        await using var c = await CenarioRelatorio.IniciarAsync();
        var turnoA = await c.Cobranca.MarcarAsync("08:00");
        var turnoOutro = await c.Cobranca.Prontuario.MarcarComoAsync(c.MedicoOutro, "08:00");
        await c.Cobranca.CobrarOkAsync(turnoA, "Debito"); // 200,00
        await c.Cobranca.CobrarOkAsync(turnoOutro, "Dinheiro"); // 180,00
        await c.MarcarStatusAsync(turnoA, "Atendido");
        await c.MarcarStatusAsync(turnoOutro, "Atendido");
        var baseQuery = "de=2026-11-18&ate=2026-11-24&agrupamento=mes";
        var tipo = c.Cobranca.Agenda.TipoId;

        var porMedico = (await c.ConsultarOkAsync($"{baseQuery}&medicoId={c.MedicoOutro}")).GetProperty("totais");
        var combinado = (await c.ConsultarOkAsync($"{baseQuery}&medicoId={c.MedicoA}&tipoAtendimentoId={tipo}")).GetProperty("totais");
        var tipoInexistente = (await c.ConsultarOkAsync($"{baseQuery}&medicoId={c.MedicoA}&tipoAtendimentoId={Guid.NewGuid()}")).GetProperty("totais");

        CenarioRelatorio.Valores(porMedico).ShouldBe((180m, 0m, 180m, 1, 1, 1));
        CenarioRelatorio.Valores(combinado).ShouldBe((200m, 0m, 200m, 1, 1, 1));
        CenarioRelatorio.Valores(tipoInexistente).ShouldBe((0m, 0m, 0m, 0, 0, 0));
    }
}

[TestClass]
public sealed class RelatorioAtendimentosTests
{
    [TestMethod]
    public async Task Paciente_com_dois_atendimentos_conta_tres_atendimentos_e_dois_pacientes_ignorando_nao_atendidos()
    {
        await using var c = await CenarioRelatorio.IniciarAsync();
        var ana = c.Cobranca.Agenda.PacienteId;
        var beto = await c.OutraPacienteAsync();
        var t1 = await c.TurnoAsync(ana, c.MedicoA, "08:00");
        var t2 = await c.TurnoAsync(ana, c.MedicoOutro, "08:30");
        var t3 = await c.TurnoAsync(beto, c.MedicoA, "09:00");
        var agendado = await c.TurnoAsync(beto, c.MedicoOutro, "09:00");
        var cancelado = await c.TurnoAsync(beto, c.MedicoA, "09:30");
        foreach (var t in new[] { t1, t2, t3 })
        {
            await c.MarcarStatusAsync(t, "Atendido");
        }

        await c.MarcarStatusAsync(cancelado, "Cancelado");
        _ = agendado;

        var r = await c.ConsultarOkAsync("de=2026-11-23&ate=2026-11-29&agrupamento=semana");

        var linha = CenarioRelatorio.Linhas(r).Single();
        linha.GetProperty("periodo").GetString().ShouldBe("2026-11-23");
        (linha.GetProperty("atendimentos").GetInt32(), linha.GetProperty("pacientesAtendidos").GetInt32()).ShouldBe((3, 2));
        r.GetProperty("totais").GetProperty("pacientesAtendidos").GetInt32().ShouldBe(2);
    }

    [TestMethod]
    public async Task Pacientes_do_total_sao_distintos_no_intervalo_e_nao_a_soma_das_semanas()
    {
        await using var c = await CenarioRelatorio.IniciarAsync();
        var ana = c.Cobranca.Agenda.PacienteId;
        var t1 = await c.TurnoAsync(ana, c.MedicoA, "08:00");
        var t2 = await c.TurnoAsync(ana, c.MedicoA, "08:00", "2026-11-30");
        await c.MarcarStatusAsync(t1, "Atendido");
        await c.MarcarStatusAsync(t2, "Atendido");

        var r = await c.ConsultarOkAsync("de=2026-11-23&ate=2026-11-30&agrupamento=semana");

        CenarioRelatorio.Linhas(r).Select(l => l.GetProperty("pacientesAtendidos").GetInt32()).ShouldBe([1, 1]);
        (r.GetProperty("totais").GetProperty("atendimentos").GetInt32(), r.GetProperty("totais").GetProperty("pacientesAtendidos").GetInt32()).ShouldBe((2, 1));
    }
}

[TestClass]
public sealed class RelatorioValidacaoEAcessoTests
{
    [TestMethod]
    [DataRow("de=2026-11-30&ate=2026-11-01&agrupamento=dia", "ate")]
    [DataRow("de=2025-11-01&ate=2026-12-05&agrupamento=mes", "ate")] // 399 dias
    [DataRow("de=2026-11-01&ate=2026-11-30&agrupamento=ano", "agrupamento")]
    [DataRow("ate=2026-11-30&agrupamento=dia", "de")]
    [DataRow("de=2026-11-01&agrupamento=dia", "ate")]
    public async Task Pedido_invalido_responde_400_com_erro_no_campo(string query, string campo)
    {
        await using var c = await CenarioRelatorio.IniciarAsync();

        var r = await c.ConsultarAsync(query);

        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(r)).GetProperty("errors").TryGetProperty(campo, out _).ShouldBeTrue();
    }

    [TestMethod]
    public async Task Intervalo_de_366_dias_e_aceito()
    {
        await using var c = await CenarioRelatorio.IniciarAsync();

        (await c.ConsultarAsync("de=2026-01-01&ate=2027-01-02&agrupamento=mes")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task Somente_administrador_consulta()
    {
        await using var c = await CenarioRelatorio.IniciarAsync();
        const string consulta = "de=2026-11-01&ate=2026-11-30&agrupamento=mes";

        (await c.ConsultarAsync(consulta, c.Cobranca.Recepcao)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await c.ConsultarAsync(consulta, c.Cobranca.Prontuario.DrA)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await c.ConsultarAsync(consulta, c.Cobranca.Fabrica.NovoNavegador())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
