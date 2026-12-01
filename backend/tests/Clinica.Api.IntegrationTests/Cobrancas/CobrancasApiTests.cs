using System.Net;
using System.Text.Json;
using Clinica.Api.IntegrationTests.Agenda;
using Clinica.Api.IntegrationTests.Infra;
using Clinica.Api.IntegrationTests.Portal;
using Clinica.Api.IntegrationTests.Prontuario;
using Clinica.Domain.Auditoria;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.IntegrationTests.Cobrancas;

/// <summary>
/// Cenário de cobrança: médico A com login e agenda de segunda (Consulta R$ 200,00), a paciente Ana e um usuário Recepção.
/// O relógio do teste é 2026-11-18 09:00 local; as cobranças entram no caixa desse dia.
/// </summary>
public sealed class CenarioCobranca : IAsyncDisposable
{
    public const string Hoje = "2026-11-18";

    public required CenarioProntuario Prontuario { get; init; }

    public required Navegador Recepcao { get; set; }

    public CenarioAgenda Agenda => Prontuario.Agenda;

    /// <summary>Move o relógio e entra de novo como Recepção, pois a sessão expira em 30 min.</summary>
    public async Task DefinirRelogioAsync(DateTimeOffset utc)
    {
        Fabrica.Relogio.SetUtcNow(utc);
        Recepcao = Fabrica.NovoNavegador();
        (await Recepcao.EntrarAsync("recepcao@clinica.test", Cadastros.Cenario.Senha)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    public ApiFactory Fabrica => Agenda.Base.Fabrica;

    public static async Task<CenarioCobranca> IniciarAsync()
    {
        var prontuario = await CenarioProntuario.IniciarAsync();
        return new CenarioCobranca { Prontuario = prontuario, Recepcao = await prontuario.Agenda.Base.EntrarComoAsync("Recepcao") };
    }

    public Task<Guid> MarcarAsync(string hora) => Prontuario.MarcarComoAsync(Prontuario.MedicoAId, hora);

    public Task<HttpResponseMessage> CobrarAsync(Guid turnoId, string meio, Navegador? como = null) =>
        (como ?? Recepcao).PostAsync("/api/v1/cobrancas", new { turnoId, meioPagamento = meio });

    public async Task<JsonElement> CobrarOkAsync(Guid turnoId, string meio)
    {
        var r = await CobrarAsync(turnoId, meio);
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await Navegador.JsonAsync(r);
    }

    public Task<HttpResponseMessage> EstornarAsync(Guid id, string? justificativa = "Lançada no turno errado") =>
        Recepcao.PostAsync($"/api/v1/cobrancas/{id}/estornar", new { justificativa });

    public async Task<JsonElement[]> DoDiaAsync(string data = Hoje) =>
        [.. (await Navegador.JsonAsync(await Recepcao.GetAsync($"/api/v1/cobrancas?data={data}"))).EnumerateArray()];

    public async Task<JsonElement[]> DosTurnosAsync(string data) =>
        [.. (await Navegador.JsonAsync(await Recepcao.GetAsync($"/api/v1/cobrancas?turnosDaData={data}"))).EnumerateArray()];

    public Task<HttpResponseMessage> FecharAsync(string data = Hoje) => Recepcao.PostAsync("/api/v1/caixa/fechamentos", new { data });

    public async Task<JsonElement> FecharOkAsync(string data = Hoje)
    {
        var r = await FecharAsync(data);
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await Navegador.JsonAsync(r);
    }

    /// <summary>Muda a tarifa do tipo Consulta (API-37) lendo a versão atual.</summary>
    public async Task AlterarTarifaAsync(decimal tarifa)
    {
        var tipo = (await Navegador.JsonAsync(await Agenda.Admin.GetAsync("/api/v1/tipos-atendimento"))).EnumerateArray().Single();
        (await Agenda.Admin.EnviarAsync(HttpMethod.Put, $"/api/v1/tipos-atendimento/{Agenda.TipoId}", new
        {
            nome = "Consulta",
            tarifaVigente = tarifa,
            ativo = true,
            versao = tipo.GetProperty("versao").GetUInt32(),
        })).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    public async Task DefinirDescontoAsync(decimal pct) =>
        (await Agenda.Admin.EnviarAsync(HttpMethod.Put, "/api/v1/parametros", new { janelaAgendaMeses = 2, descontoDinheiroPercentual = pct, antecedenciaCancelamentoHoras = 24 }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

    public static decimal Dec(JsonElement e, string prop) => e.GetProperty(prop).GetDecimal();

    public async ValueTask DisposeAsync() => await Prontuario.DisposeAsync();
}

[TestClass]
public sealed class RegistroDeCobrancaTests
{
    [TestMethod]
    public async Task Hu08_dinheiro_200_tem_desconto_20_e_final_180_com_funcionario_e_auditoria()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var turno = await c.MarcarAsync("08:00");

        var cobranca = await c.CobrarOkAsync(turno, "Dinheiro");

        (CenarioCobranca.Dec(cobranca, "valorBruto"), CenarioCobranca.Dec(cobranca, "percentualDesconto"), CenarioCobranca.Dec(cobranca, "desconto"),
            CenarioCobranca.Dec(cobranca, "valorFinal")).ShouldBe((200m, 10m, 20m, 180m));
        var lista = (await c.DoDiaAsync()).Single();
        lista.GetProperty("funcionarioNome").GetString().ShouldBe("Usuário Recepcao");
        lista.GetProperty("pacienteNome").GetString().ShouldBe("Ana Silva");
        lista.GetProperty("registradaEm").GetString()!.ShouldEndWith("-03:00");
        var id = cobranca.GetProperty("id").GetGuid();
        (await c.Fabrica.ComoDonoAsync(db => db.Auditoria.CountAsync(a => a.Entidade == "Cobranca" && a.EntidadeId == id && a.Acao == AcaoAuditoria.Criacao && a.UsuarioId != null)))
            .ShouldBe(1);
    }

    [TestMethod]
    public async Task Hu08_debito_e_credito_nao_tem_desconto()
    {
        await using var c = await CenarioCobranca.IniciarAsync();

        var debito = await c.CobrarOkAsync(await c.MarcarAsync("08:00"), "Debito");
        var credito = await c.CobrarOkAsync(await c.MarcarAsync("08:30"), "Credito");

        foreach (var x in new[] { debito, credito })
        {
            (CenarioCobranca.Dec(x, "desconto"), CenarioCobranca.Dec(x, "valorFinal")).ShouldBe((0m, 200m));
        }
    }

    [TestMethod]
    public async Task Previa_calcula_sem_gravar_e_valida_entrada()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var turno = await c.MarcarAsync("08:00");

        var r = await c.Recepcao.GetAsync($"/api/v1/cobrancas/previa?turnoId={turno}&meioPagamento=Dinheiro");

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        var p = await Navegador.JsonAsync(r);
        (CenarioCobranca.Dec(p, "valorBruto"), CenarioCobranca.Dec(p, "percentualDesconto"), CenarioCobranca.Dec(p, "desconto"), CenarioCobranca.Dec(p, "valorFinal"))
            .ShouldBe((200m, 10m, 20m, 180m));
        (await c.DoDiaAsync()).ShouldBeEmpty();
        (await c.Recepcao.GetAsync($"/api/v1/cobrancas/previa?turnoId={turno}&meioPagamento=Pix")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await c.Recepcao.GetAsync($"/api/v1/cobrancas/previa?turnoId={Guid.NewGuid()}&meioPagamento=Debito")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public async Task Turno_inexistente_404_e_meio_invalido_400()
    {
        await using var c = await CenarioCobranca.IniciarAsync();

        (await c.CobrarAsync(Guid.NewGuid(), "Dinheiro")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var invalido = await c.CobrarAsync(await c.MarcarAsync("08:00"), "Pix");
        invalido.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(invalido)).GetProperty("errors").TryGetProperty("meioPagamento", out _).ShouldBeTrue();
    }

    [TestMethod]
    public async Task Turno_cancelado_responde_422_e_turno_ja_cobrado_409()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var cancelado = await c.MarcarAsync("08:00");
        (await c.Recepcao.PostAsync($"/api/v1/turnos/{cancelado}/cancelar", new { })).StatusCode.ShouldBe(HttpStatusCode.OK);
        var cobrado = await c.MarcarAsync("08:30");
        await c.CobrarOkAsync(cobrado, "Debito");

        var r1 = await c.CobrarAsync(cancelado, "Debito");
        var r2 = await c.CobrarAsync(cobrado, "Dinheiro");

        (r1.StatusCode, await CenarioAgenda.CodigoAsync(r1)).ShouldBe((HttpStatusCode.UnprocessableEntity, "cobranca.turno_cancelado"));
        (r2.StatusCode, await CenarioAgenda.CodigoAsync(r2)).ShouldBe((HttpStatusCode.Conflict, "cobranca.turno_ja_cobrado"));
        (await c.DoDiaAsync()).Length.ShouldBe(1);
    }

    [TestMethod]
    public async Task Cobranca_concorrente_do_mesmo_turno_tem_um_201_e_um_409()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var turno = await c.MarcarAsync("08:00");

        var respostas = await Task.WhenAll(c.CobrarAsync(turno, "Dinheiro"), c.CobrarAsync(turno, "Debito"));

        respostas.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.Created, HttpStatusCode.Conflict]);
        (await CenarioAgenda.CodigoAsync(respostas.Single(r => r.StatusCode == HttpStatusCode.Conflict))).ShouldBe("cobranca.turno_ja_cobrado");
        (await c.DoDiaAsync()).Length.ShouldBe(1);
    }

    [TestMethod]
    public async Task Medico_e_paciente_recebem_403_em_cobrancas_e_caixa()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var turno = await c.MarcarAsync("08:00");
        var paciente = await c.Agenda.Base.EntrarComoAsync("Paciente");

        foreach (var nav in new[] { c.Prontuario.DrA, paciente })
        {
            (await nav.GetAsync($"/api/v1/cobrancas/previa?turnoId={turno}&meioPagamento=Dinheiro")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await c.CobrarAsync(turno, "Dinheiro", nav)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await nav.GetAsync($"/api/v1/cobrancas?data={CenarioCobranca.Hoje}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await nav.PostAsync("/api/v1/caixa/fechamentos", new { data = CenarioCobranca.Hoje })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await nav.GetAsync($"/api/v1/caixa/fechamentos/{CenarioCobranca.Hoje}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [TestMethod]
    public async Task Pagamento_antes_da_consulta_continua_intacto_quando_o_turno_e_atendido()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var turno = await c.MarcarAsync("08:00");
        await c.CobrarOkAsync(turno, "Dinheiro");

        (await c.Prontuario.RegistrarAsync(c.Prontuario.DrA, new { turnoId = turno, motivo = "Consulta" })).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await c.Prontuario.StatusDoTurnoAsync(c.Prontuario.MedicoAId)).ShouldBe("Atendido");
        var cobranca = (await c.DoDiaAsync()).Single();
        (cobranca.GetProperty("estornada").GetBoolean(), CenarioCobranca.Dec(cobranca, "valorFinal")).ShouldBe((false, 180m));
    }

    [TestMethod]
    public async Task Pagamento_depois_do_atendimento_e_aceito()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var turno = await c.MarcarAsync("08:00");
        (await c.Prontuario.RegistrarAsync(c.Prontuario.DrA, new { turnoId = turno, motivo = "Consulta" })).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await c.CobrarAsync(turno, "Credito")).StatusCode.ShouldBe(HttpStatusCode.Created);
    }
}

[TestClass]
public sealed class SnapshotDeCobrancaTests
{
    [TestMethod]
    public async Task Hu10_alterar_tarifa_nao_muda_cobranca_registrada()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        await c.AlterarTarifaAsync(150m);
        await c.CobrarOkAsync(await c.MarcarAsync("08:00"), "Debito");

        await c.AlterarTarifaAsync(170m);
        var nova = await c.CobrarOkAsync(await c.MarcarAsync("08:30"), "Debito");

        CenarioCobranca.Dec(nova, "valorBruto").ShouldBe(170m);
        (await c.DoDiaAsync()).Select(x => CenarioCobranca.Dec(x, "valorBruto")).ShouldBe([150m, 170m]);
    }

    [TestMethod]
    public async Task Percentual_alterado_depois_nao_muda_cobranca_registrada_e_vale_para_as_novas()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        await c.CobrarOkAsync(await c.MarcarAsync("08:00"), "Dinheiro");

        await c.DefinirDescontoAsync(15m);
        var nova = await c.CobrarOkAsync(await c.MarcarAsync("08:30"), "Dinheiro");

        (CenarioCobranca.Dec(nova, "percentualDesconto"), CenarioCobranca.Dec(nova, "desconto")).ShouldBe((15m, 30m));
        var antiga = (await c.DoDiaAsync())[0];
        (CenarioCobranca.Dec(antiga, "percentualDesconto"), CenarioCobranca.Dec(antiga, "desconto")).ShouldBe((10m, 20m));
    }
}

[TestClass]
public sealed class EstornoTests
{
    [TestMethod]
    public async Task Estorno_guarda_justificativa_e_usuario_sem_apagar_e_libera_o_turno()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var turno = await c.MarcarAsync("08:00");
        var id = (await c.CobrarOkAsync(turno, "Debito")).GetProperty("id").GetGuid();

        var r = await c.EstornarAsync(id);

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Navegador.JsonAsync(r)).GetProperty("estornada").GetBoolean().ShouldBeTrue();
        var estornada = (await c.DoDiaAsync()).Single();
        estornada.GetProperty("justificativaEstorno").GetString().ShouldBe("Lançada no turno errado");
        estornada.GetProperty("estornadaPorNome").GetString().ShouldBe("Usuário Recepcao");
        estornada.GetProperty("estornadaEm").GetString()!.ShouldEndWith("-03:00");
        (await c.CobrarAsync(turno, "Dinheiro")).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await c.DoDiaAsync()).Length.ShouldBe(2);
    }

    [TestMethod]
    public async Task Estorno_grava_linha_Estorno_na_auditoria_com_usuario_e_colunas_alteradas()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var id = (await c.CobrarOkAsync(await c.MarcarAsync("08:00"), "Debito")).GetProperty("id").GetGuid();
        (await c.EstornarAsync(id)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var linhas = await c.Fabrica.ComoDonoAsync(db =>
            db.Auditoria.Where(a => a.Entidade == "Cobranca" && a.EntidadeId == id).OrderBy(a => a.OcorridoEm).ToListAsync());

        linhas.Select(a => a.Acao).ShouldBe([AcaoAuditoria.Criacao, AcaoAuditoria.Estorno]);
        var estorno = linhas[1];
        estorno.UsuarioId.ShouldNotBeNull();
        estorno.Perfil.ShouldBe("Recepcao");
        estorno.DadosAntes.ShouldNotBeNull().ShouldContain("estornada_em");
        estorno.DadosDepois.ShouldNotBeNull().ShouldContain("justificativa_estorno");
    }

    [TestMethod]
    public async Task Sem_justificativa_400_e_ja_estornada_422()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var id = (await c.CobrarOkAsync(await c.MarcarAsync("08:00"), "Debito")).GetProperty("id").GetGuid();

        var vazia = await c.EstornarAsync(id, " ");
        vazia.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(vazia)).GetProperty("errors").TryGetProperty("justificativa", out _).ShouldBeTrue();
        (await c.EstornarAsync(id, new string('x', 501))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await c.EstornarAsync(id)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var repetido = await c.EstornarAsync(id);
        (repetido.StatusCode, await CenarioAgenda.CodigoAsync(repetido)).ShouldBe((HttpStatusCode.UnprocessableEntity, "cobranca.ja_estornada"));
        (await c.EstornarAsync(Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public async Task Pagamento_antecipado_fica_cobrado_no_dia_do_turno_e_entra_no_caixa_do_dia_do_pagamento()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        // O turno é na segunda 2026-11-23 e o relógio do teste marca 2026-11-18 (dia do pagamento).
        var turno = await c.MarcarAsync("08:00");
        await c.CobrarOkAsync(turno, "Dinheiro");

        var doTurno = await c.DosTurnosAsync(CenarioAgenda.Segunda);

        (await c.DoDiaAsync(CenarioAgenda.Segunda)).ShouldBeEmpty();
        (await c.DoDiaAsync()).Length.ShouldBe(1);
        doTurno.Single().GetProperty("turnoId").GetGuid().ShouldBe(turno);
        doTurno.Single().GetProperty("registradaEm").GetString()!.ShouldStartWith(CenarioCobranca.Hoje);
        (await c.DosTurnosAsync("2026-11-24")).ShouldBeEmpty();
        (await CenarioAgenda.CodigoAsync(await c.Recepcao.GetAsync("/api/v1/cobrancas"))).ShouldBe("validacao.invalida");
        var duplo = await c.Recepcao.GetAsync($"/api/v1/cobrancas?data={CenarioCobranca.Hoje}&turnosDaData={CenarioAgenda.Segunda}");
        duplo.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var f = await c.FecharOkAsync();
        (CenarioCobranca.Dec(f, "totalDinheiro"), f.GetProperty("quantidadeCobrancas").GetInt32()).ShouldBe((180m, 1));
    }

    [TestMethod]
    public async Task Dia_sem_cobrancas_lista_vazia()
    {
        await using var c = await CenarioCobranca.IniciarAsync();

        (await c.DoDiaAsync("2026-11-10")).ShouldBeEmpty();
    }
}

[TestClass]
public sealed class FechamentoDeCaixaTests
{
    [TestMethod]
    public async Task Hu09_fechamento_diario_soma_por_meio_descontos_e_total_geral_e_vincula()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        await c.CobrarOkAsync(await c.MarcarAsync("08:00"), "Dinheiro");
        await c.CobrarOkAsync(await c.MarcarAsync("08:30"), "Credito");
        await c.AlterarTarifaAsync(150m);
        await c.CobrarOkAsync(await c.MarcarAsync("09:00"), "Debito");

        var f = await c.FecharOkAsync();

        (CenarioCobranca.Dec(f, "totalDinheiro"), CenarioCobranca.Dec(f, "totalCredito"), CenarioCobranca.Dec(f, "totalDebito"),
            CenarioCobranca.Dec(f, "totalDescontos"), CenarioCobranca.Dec(f, "totalEstornos"), CenarioCobranca.Dec(f, "totalGeral"),
            f.GetProperty("quantidadeCobrancas").GetInt32()).ShouldBe((180m, 200m, 150m, 20m, 0m, 530m, 3));
        f.GetProperty("funcionarioNome").GetString().ShouldBe("Usuário Recepcao");
        var consulta = await Navegador.JsonAsync(await c.Recepcao.GetAsync($"/api/v1/caixa/fechamentos/{CenarioCobranca.Hoje}"));
        CenarioCobranca.Dec(consulta, "totalGeral").ShouldBe(530m);
        consulta.GetProperty("fechadoEm").GetString()!.ShouldEndWith("-03:00");
        (await c.Fabrica.ComoDonoAsync(db => db.Cobrancas.CountAsync(x => x.FechamentoCaixaId != null))).ShouldBe(3);
    }

    [TestMethod]
    public async Task Dia_sem_cobrancas_fecha_zerado_e_data_futura_e_recusada()
    {
        await using var c = await CenarioCobranca.IniciarAsync();

        var f = await c.FecharOkAsync("2026-11-10");
        var futura = await c.FecharAsync("2026-11-19");

        (CenarioCobranca.Dec(f, "totalGeral"), f.GetProperty("quantidadeCobrancas").GetInt32()).ShouldBe((0m, 0));
        (futura.StatusCode, await CenarioAgenda.CodigoAsync(futura)).ShouldBe((HttpStatusCode.UnprocessableEntity, "caixa.data_futura"));
        (await c.Recepcao.GetAsync("/api/v1/caixa/fechamentos/2026-11-11")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public async Task Estorno_no_mesmo_dia_entra_nos_meios_e_nos_estornos()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var debito = (await c.CobrarOkAsync(await c.MarcarAsync("08:00"), "Debito")).GetProperty("id").GetGuid();
        await c.CobrarOkAsync(await c.MarcarAsync("08:30"), "Dinheiro");
        (await c.EstornarAsync(debito)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var f = await c.FecharOkAsync();

        (CenarioCobranca.Dec(f, "totalDebito"), CenarioCobranca.Dec(f, "totalDinheiro"), CenarioCobranca.Dec(f, "totalEstornos"), CenarioCobranca.Dec(f, "totalGeral"))
            .ShouldBe((200m, 180m, 200m, 180m));
    }

    [TestMethod]
    public async Task Estorno_de_cobranca_de_dia_fechado_entra_no_caixa_do_dia_do_estorno()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        await c.AlterarTarifaAsync(150m);
        var id = (await c.CobrarOkAsync(await c.MarcarAsync("08:00"), "Debito")).GetProperty("id").GetGuid();
        await c.FecharOkAsync();

        await c.DefinirRelogioAsync(c.Fabrica.Relogio.GetUtcNow().AddDays(1));
        (await c.EstornarAsync(id)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var diaDoEstorno = await c.FecharOkAsync("2026-11-19");

        (CenarioCobranca.Dec(diaDoEstorno, "totalEstornos"), CenarioCobranca.Dec(diaDoEstorno, "totalGeral"), diaDoEstorno.GetProperty("quantidadeCobrancas").GetInt32())
            .ShouldBe((150m, -150m, 0));
        var diaDaCobranca = await Navegador.JsonAsync(await c.Recepcao.GetAsync($"/api/v1/caixa/fechamentos/{CenarioCobranca.Hoje}"));
        (CenarioCobranca.Dec(diaDaCobranca, "totalDebito"), CenarioCobranca.Dec(diaDaCobranca, "totalEstornos"), CenarioCobranca.Dec(diaDaCobranca, "totalGeral"))
            .ShouldBe((150m, 0m, 150m));
    }

    [TestMethod]
    public async Task Cobranca_as_23h30_locais_entra_no_dia_local()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var turno = await c.MarcarAsync("08:00");
        // 2026-11-18 23:30 em São Paulo = 2026-11-19 02:30 UTC.
        await c.DefinirRelogioAsync(new DateTimeOffset(2026, 11, 19, 2, 30, 0, TimeSpan.Zero));
        await c.CobrarOkAsync(turno, "Debito");

        (await c.DoDiaAsync()).Length.ShouldBe(1);
        (await c.DoDiaAsync("2026-11-19")).ShouldBeEmpty();
        (await c.FecharOkAsync()).GetProperty("quantidadeCobrancas").GetInt32().ShouldBe(1);
    }

    [TestMethod]
    public async Task Fechamento_repetido_e_concorrente_responde_409()
    {
        await using var c = await CenarioCobranca.IniciarAsync();

        var respostas = await Task.WhenAll(c.FecharAsync(), c.FecharAsync());
        var repetido = await c.FecharAsync();

        respostas.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.Created, HttpStatusCode.Conflict]);
        (repetido.StatusCode, await CenarioAgenda.CodigoAsync(repetido)).ShouldBe((HttpStatusCode.Conflict, "caixa.ja_fechado"));
        (await c.Fabrica.ComoDonoAsync(db => db.FechamentosCaixa.CountAsync())).ShouldBe(1);
    }
}

[TestClass]
public sealed class CaixaFechadoTests
{
    [TestMethod]
    public async Task Com_o_caixa_de_hoje_fechado_registro_e_estorno_sao_recusados()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var id = (await c.CobrarOkAsync(await c.MarcarAsync("08:00"), "Debito")).GetProperty("id").GetGuid();
        var outro = await c.MarcarAsync("08:30");
        await c.FecharOkAsync();

        var cobranca = await c.CobrarAsync(outro, "Debito");
        var estorno = await c.EstornarAsync(id);

        (cobranca.StatusCode, await CenarioAgenda.CodigoAsync(cobranca)).ShouldBe((HttpStatusCode.UnprocessableEntity, "caixa.fechado"));
        (estorno.StatusCode, await CenarioAgenda.CodigoAsync(estorno)).ShouldBe((HttpStatusCode.UnprocessableEntity, "caixa.fechado"));
        var lista = await c.DoDiaAsync();
        (lista.Length, lista[0].GetProperty("estornada").GetBoolean()).ShouldBe((1, false));
    }

    [TestMethod]
    public async Task Cobranca_concorrente_ao_fechamento_nunca_fica_fora_dele()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var turnos = new[] { await c.MarcarAsync("08:00"), await c.MarcarAsync("08:30"), await c.MarcarAsync("09:00"), await c.MarcarAsync("09:30") };

        await Task.WhenAll([.. turnos.Select(t => c.CobrarAsync(t, "Debito")), c.FecharAsync()]);

        (await c.Fabrica.ComoDonoAsync(db => db.Cobrancas.CountAsync(x => x.FechamentoCaixaId == null))).ShouldBe(0);
        var f = await Navegador.JsonAsync(await c.Recepcao.GetAsync($"/api/v1/caixa/fechamentos/{CenarioCobranca.Hoje}"));
        f.GetProperty("quantidadeCobrancas").GetInt32().ShouldBe((await c.DoDiaAsync()).Length);
    }
}

[TestClass]
public sealed class TurnoPagoTests
{
    [TestMethod]
    public async Task Recepcao_nao_cancela_turno_com_cobranca_ativa_mas_cancela_depois_do_estorno()
    {
        await using var c = await CenarioCobranca.IniciarAsync();
        var turno = await c.MarcarAsync("08:00");
        var id = (await c.CobrarOkAsync(turno, "Dinheiro")).GetProperty("id").GetGuid();

        var recusado = await c.Recepcao.PostAsync($"/api/v1/turnos/{turno}/cancelar", new { });

        (recusado.StatusCode, await CenarioAgenda.CodigoAsync(recusado)).ShouldBe((HttpStatusCode.UnprocessableEntity, "turno.possui_cobranca"));
        (await c.Prontuario.StatusDoTurnoAsync(c.Prontuario.MedicoAId)).ShouldBe("Agendado");
        (await c.EstornarAsync(id)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.Recepcao.PostAsync($"/api/v1/turnos/{turno}/cancelar", new { })).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task Portal_nao_cancela_turno_pago_dentro_do_prazo()
    {
        await using var p = await CenarioPortalTurnos.IniciarAsync();
        var turno = await p.MarcarOkAsync("08:00");
        (await p.Controles.Recepcao.PostAsync("/api/v1/cobrancas", new { turnoId = turno, meioPagamento = "Debito" })).StatusCode.ShouldBe(HttpStatusCode.Created);

        var r = await p.CancelarAsync(turno);

        var problema = await Navegador.JsonAsync(r);
        (r.StatusCode, problema.GetProperty("code").GetString()).ShouldBe((HttpStatusCode.UnprocessableEntity, "turno.possui_cobranca"));
        problema.GetProperty("detail").GetString()!.ShouldContain("contato com a clínica");
        (await p.MeusTurnosAsync()).Single().GetProperty("status").GetString().ShouldBe("Agendado");
    }
}
