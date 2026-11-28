using Clinica.Domain.Cadastros;
using Clinica.Domain.Shared;

namespace Clinica.Domain.Tests.Cadastros;

[TestClass]
public sealed class CadastrosTests
{
    private static FaixaAgenda Faixa(int dia, string inicio, string fim, int duracao = 30) =>
        new(dia, TimeOnly.Parse(inicio), TimeOnly.Parse(fim), duracao);

    private static Medico NovoMedico() => new(Guid.CreateVersion7(), "Dra. Ana", "Clínica geral", "CRM-1");

    [TestMethod]
    public void Agenda_substitui_por_inteiro()
    {
        var m = NovoMedico();
        m.SubstituirAgenda([Faixa(1, "08:00", "12:00")]);
        m.SubstituirAgenda([Faixa(3, "14:00", "18:00")]);

        m.Agenda.Count.ShouldBe(1);
        m.Agenda.Single().DiaSemana.ShouldBe(3);
    }

    [TestMethod]
    public void Faixas_sobrepostas_no_mesmo_dia_sao_rejeitadas_e_mantem_a_agenda()
    {
        var m = NovoMedico();
        m.SubstituirAgenda([Faixa(1, "08:00", "12:00")]);

        var ex = Should.Throw<DomainException>(() => m.SubstituirAgenda([Faixa(2, "08:00", "12:00"), Faixa(2, "11:00", "14:00")]));

        ex.Codigo.ShouldBe("agenda.faixas_sobrepostas");
        m.Agenda.Single().DiaSemana.ShouldBe(1);
    }

    [TestMethod]
    public void Faixas_contiguas_ou_em_dias_diferentes_nao_se_sobrepoem()
    {
        var m = NovoMedico();
        m.SubstituirAgenda([Faixa(1, "08:00", "12:00"), Faixa(1, "12:00", "14:00"), Faixa(2, "08:00", "12:00")]);
        m.Agenda.Count.ShouldBe(3);
    }

    [TestMethod]
    [DataRow(5)]
    [DataRow(240)]
    public void Duracao_nos_limites_e_aceita(int duracao) => Faixa(1, "08:00", "12:00", duracao).DuracaoTurnoMin.ShouldBe(duracao);

    [TestMethod]
    [DataRow(4)]
    [DataRow(241)]
    public void Duracao_fora_dos_limites_e_rejeitada(int duracao) =>
        Should.Throw<DomainException>(() => Faixa(1, "08:00", "12:00", duracao)).Codigo.ShouldBe("agenda.duracao_invalida");

    [TestMethod]
    [DataRow("12:00", "12:00")]
    [DataRow("12:00", "08:00")]
    public void Fim_menor_ou_igual_ao_inicio_e_rejeitado(string inicio, string fim) =>
        Should.Throw<DomainException>(() => Faixa(1, inicio, fim)).Codigo.ShouldBe("agenda.faixa_invalida");

    [TestMethod]
    [DataRow(-1)]
    [DataRow(7)]
    public void Dia_fora_de_0_a_6_e_rejeitado(int dia) =>
        Should.Throw<DomainException>(() => Faixa(dia, "08:00", "12:00")).Codigo.ShouldBe("agenda.dia_invalido");

    [TestMethod]
    public void Tipo_de_atendimento_rejeita_tarifa_negativa_na_criacao_e_na_edicao()
    {
        Should.Throw<DomainException>(() => new TipoAtendimento("Consulta", -1m));
        var t = new TipoAtendimento("Consulta", 200m);
        Should.Throw<DomainException>(() => t.Atualizar("Consulta", -0.01m, true));
        t.Atualizar("Consulta", 0m, false);
        t.TarifaVigente.ShouldBe(0m);
        t.Ativo.ShouldBeFalse();
    }
}
