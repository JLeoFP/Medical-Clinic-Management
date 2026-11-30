using Clinica.Domain.Agenda;
using Clinica.Domain.Cobrancas;
using Clinica.Domain.Shared;

namespace Clinica.Domain.Tests.Cobrancas;

[TestClass]
public sealed class CalculadoraCobrancaTests
{
    [TestMethod]
    [DataRow(200.00, "Dinheiro", 10.00, 20.00, 180.00)]
    [DataRow(200.00, "Debito", 10.00, 0.00, 200.00)]
    [DataRow(200.00, "Credito", 10.00, 0.00, 200.00)]
    [DataRow(150.00, "Dinheiro", 15.00, 22.50, 127.50)]
    [DataRow(99.95, "Dinheiro", 10.00, 10.00, 89.95)]
    [DataRow(200.00, "Dinheiro", 0.00, 0.00, 200.00)]
    [DataRow(0.00, "Dinheiro", 10.00, 0.00, 0.00)]
    public void Calcula_desconto_so_no_dinheiro_com_arredondamento(double tarifa, string meio, double pct, double desconto, double final)
    {
        var v = CalculadoraCobranca.Calcular((decimal)tarifa, Enum.Parse<MeioPagamento>(meio), (decimal)pct);

        v.ValorBruto.ShouldBe((decimal)tarifa);
        v.Desconto.ShouldBe((decimal)desconto);
        v.ValorFinal.ShouldBe((decimal)final);
        v.PercentualDesconto.ShouldBe(meio == "Dinheiro" ? (decimal)pct : 0m);
    }
}

[TestClass]
public sealed class CobrancaTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 18, 12, 0, 0, TimeSpan.Zero);

    private static Turno NovoTurno() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Agora.AddDays(1), 30, OrigemTurno.Recepcao, Agora);

    [TestMethod]
    public void Registro_copia_o_turno_e_guarda_o_snapshot()
    {
        var turno = NovoTurno();
        var funcionario = Guid.NewGuid();

        var c = new Cobranca(turno, MeioPagamento.Dinheiro, 200m, 10m, funcionario, Agora);

        (c.TurnoId, c.PacienteId, c.MedicoId, c.TipoAtendimentoId).ShouldBe((turno.Id, turno.PacienteId, turno.MedicoId, turno.TipoAtendimentoId));
        (c.ValorBruto, c.PercentualDesconto, c.Desconto, c.ValorFinal).ShouldBe((200m, 10m, 20m, 180m));
        (c.FuncionarioId, c.RegistradaEm, c.Estornada).ShouldBe((funcionario, Agora, false));
    }

    [TestMethod]
    public void Turno_atendido_pode_ser_cobrado_e_cancelado_nao()
    {
        var atendido = NovoTurno();
        atendido.MarcarAtendido(Agora);
        _ = new Cobranca(atendido, MeioPagamento.Debito, 200m, 10m, Guid.NewGuid(), Agora);

        var cancelado = NovoTurno();
        cancelado.Cancelar(null, Agora);
        Should.Throw<DomainException>(() => new Cobranca(cancelado, MeioPagamento.Debito, 200m, 10m, Guid.NewGuid(), Agora))
            .Codigo.ShouldBe("cobranca.turno_cancelado");
    }

    [TestMethod]
    public void Estorno_guarda_justificativa_e_nao_repete()
    {
        var c = new Cobranca(NovoTurno(), MeioPagamento.Credito, 200m, 10m, Guid.NewGuid(), Agora);
        var usuario = Guid.NewGuid();

        c.Estornar("  lançado no turno errado ", usuario, Agora.AddHours(1));

        (c.Estornada, c.EstornadaEm, c.EstornadaPor, c.JustificativaEstorno).ShouldBe((true, Agora.AddHours(1), usuario, "lançado no turno errado"));
        Should.Throw<DomainException>(() => c.Estornar("outra", usuario, Agora)).Codigo.ShouldBe("cobranca.ja_estornada");
        Should.Throw<ArgumentException>(() => new Cobranca(NovoTurno(), MeioPagamento.Credito, 1m, 0m, usuario, Agora).Estornar(" ", usuario, Agora));
    }

    [TestMethod]
    public void Totais_somam_registradas_por_meio_inclusive_estornadas_e_vinculam()
    {
        var dinheiro = new Cobranca(NovoTurno(), MeioPagamento.Dinheiro, 200m, 10m, Guid.NewGuid(), Agora);
        var debito = new Cobranca(NovoTurno(), MeioPagamento.Debito, 200m, 10m, Guid.NewGuid(), Agora);
        debito.Estornar("erro", Guid.NewGuid(), Agora);

        var totais = TotaisCaixa.De([dinheiro, debito], estornos: 200m);
        var f = new FechamentoCaixa(new DateOnly(2026, 11, 18), totais, Guid.NewGuid(), Agora);
        dinheiro.VincularAo(f);

        totais.ShouldBe(new TotaisCaixa(180m, 0m, 200m, 20m, 200m, 2));
        f.TotalGeral.ShouldBe(180m);
        dinheiro.FechamentoCaixaId.ShouldBe(f.Id);
    }

    [TestMethod]
    public void Fechamento_calcula_o_total_geral_descontando_estornos()
    {
        var f = new FechamentoCaixa(new DateOnly(2026, 11, 18), new TotaisCaixa(180m, 200m, 150m, 20m, 200m, 3), Guid.NewGuid(), Agora);

        f.TotalGeral.ShouldBe(330m);
        (f.TotalDinheiro, f.TotalCredito, f.TotalDebito, f.TotalDescontos, f.TotalEstornos, f.QuantidadeCobrancas).ShouldBe((180m, 200m, 150m, 20m, 200m, 3));
        new FechamentoCaixa(new DateOnly(2026, 11, 19), new TotaisCaixa(0, 0, 0, 0, 150m, 0), Guid.NewGuid(), Agora).TotalGeral.ShouldBe(-150m);
    }
}
