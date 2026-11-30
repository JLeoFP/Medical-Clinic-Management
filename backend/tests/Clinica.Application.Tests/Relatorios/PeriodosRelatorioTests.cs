using Clinica.Application.Relatorios;

namespace Clinica.Application.Tests.Relatorios;

[TestClass]
public sealed class PeriodosRelatorioTests
{
    private static readonly DadosRelatorio Vazio = new([], [], []);

    private static DateOnly D(int ano, int mes, int dia) => new(ano, mes, dia);

    [TestMethod]
    public void Semana_iniciada_antes_de_de_comeca_na_segunda_e_soma_so_o_que_veio()
    {
        // 2026-11-01 é domingo: a primeira semana começa em 2026-10-26.
        var dados = new DadosRelatorio([new(D(2026, 10, 26), 100m, 1), new(D(2026, 11, 2), 50m, 2)], [], []);

        var r = PeriodosRelatorio.Montar(D(2026, 11, 1), D(2026, 11, 10), AgrupamentoRelatorio.Semana, dados);

        r.Linhas.Select(l => l.Periodo).ShouldBe([D(2026, 10, 26), D(2026, 11, 2), D(2026, 11, 9)]);
        r.Linhas.Select(l => l.Cobrado).ShouldBe([100m, 50m, 0m]);
        r.Totais.Cobrado.ShouldBe(150m);
        r.Totais.QuantidadeCobrancas.ShouldBe(3);
    }

    [TestMethod]
    public void Mes_parcial_gera_uma_linha_por_mes_do_intervalo()
    {
        var r = PeriodosRelatorio.Montar(D(2026, 10, 15), D(2026, 11, 30), AgrupamentoRelatorio.Mes, Vazio);

        r.Linhas.Select(l => l.Periodo).ShouldBe([D(2026, 10, 1), D(2026, 11, 1)]);
        r.Agrupamento.ShouldBe("mes");
    }

    [TestMethod]
    public void Intervalo_de_um_dia_gera_uma_linha()
    {
        PeriodosRelatorio.Montar(D(2026, 11, 24), D(2026, 11, 24), AgrupamentoRelatorio.Dia, Vazio).Linhas.Count.ShouldBe(1);
    }

    [TestMethod]
    public void Periodo_sem_movimento_aparece_com_zeros()
    {
        var dados = new DadosRelatorio([new(D(2026, 11, 23), 380m, 2)], [], []);

        var r = PeriodosRelatorio.Montar(D(2026, 11, 23), D(2026, 11, 25), AgrupamentoRelatorio.Dia, dados);

        r.Linhas.Count.ShouldBe(3);
        r.Linhas[0].Faturamento.ShouldBe(380m);
        r.Linhas[1].ShouldBe(new LinhaRelatorioDto(D(2026, 11, 24), 0m, 0m, 0m, 0, 0, 0));
        r.Totais.ShouldBe(new TotaisRelatorioDto(380m, 0m, 380m, 2, 0, 0));
    }

    [TestMethod]
    public void Faturamento_pode_ser_negativo_quando_so_ha_estornos()
    {
        var dados = new DadosRelatorio([], [new(D(2026, 11, 25), 200m, 1)], []);

        var r = PeriodosRelatorio.Montar(D(2026, 11, 25), D(2026, 11, 25), AgrupamentoRelatorio.Dia, dados);

        r.Linhas[0].Faturamento.ShouldBe(-200m);
        r.Totais.Faturamento.ShouldBe(-200m);
    }

    [TestMethod]
    public void Pacientes_do_total_vem_do_rollup_e_nao_da_soma_das_linhas()
    {
        var dados = new DadosRelatorio([], [], [new(D(2026, 11, 23), 2, 1), new(D(2026, 11, 25), 1, 1), new(null, 3, 1)]);

        var r = PeriodosRelatorio.Montar(D(2026, 11, 23), D(2026, 11, 25), AgrupamentoRelatorio.Dia, dados);

        r.Totais.Atendimentos.ShouldBe(3);
        r.Totais.PacientesAtendidos.ShouldBe(1);
    }

    [TestMethod]
    [DataRow("dia", true)]
    [DataRow("SEMANA", true)]
    [DataRow("mes", true)]
    [DataRow("ano", false)]
    [DataRow(null, false)]
    public void Interpreta_agrupamento(string? texto, bool valido) => PeriodosRelatorio.TentarInterpretar(texto, out _).ShouldBe(valido);
}
