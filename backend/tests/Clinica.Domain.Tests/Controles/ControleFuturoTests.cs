using Clinica.Domain.Controles;
using Clinica.Domain.Shared;

namespace Clinica.Domain.Tests.Controles;

[TestClass]
public sealed class ControleFuturoTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 18);

    private static ControleFuturo Novo(int quantidade = 6, UnidadePrazo unidade = UnidadePrazo.Meses, int janela = 2) =>
        ControleFuturo.PorPrazo(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new PrazoControle(quantidade, unidade), Hoje, Hoje, janela);

    [TestMethod]
    public void Seis_meses_a_partir_de_2026_11_18_caem_em_2027_05_18_e_ficam_pendentes()
    {
        var c = Novo();

        c.DataPrevista.ShouldBe(new DateOnly(2027, 5, 18));
        c.Status.ShouldBe(StatusControle.Pendente);
        (c.PrazoQuantidade, c.PrazoUnidade).ShouldBe((6, UnidadePrazo.Meses));
    }

    [TestMethod]
    public void Tres_semanas_caem_em_2026_12_09()
    {
        Novo(3, UnidadePrazo.Semanas).DataPrevista.ShouldBe(new DateOnly(2026, 12, 9));
    }

    [TestMethod]
    public void Dentro_da_janela_nasce_NaJanela_e_o_ultimo_dia_da_janela_conta()
    {
        Novo(1).Status.ShouldBe(StatusControle.NaJanela);
        Novo(2).Status.ShouldBe(StatusControle.NaJanela); // 2027-01-18 = hoje + 2 meses
        Novo(9, UnidadePrazo.Semanas).Status.ShouldBe(StatusControle.Pendente); // 2027-01-20
    }

    [TestMethod]
    public void Data_aproximada_futura_e_aceita_e_a_passada_recusada()
    {
        var c = ControleFuturo.PorData(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2027, 8, 1), Hoje, 2);

        c.DataPrevista.ShouldBe(new DateOnly(2027, 8, 1));
        c.PrazoQuantidade.ShouldBeNull();
        Should.Throw<DomainException>(() => ControleFuturo.PorData(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Hoje.AddDays(-1), Hoje, 2))
            .Codigo.ShouldBe("controle.data_passada");
    }

    [TestMethod]
    public void Fluxo_completo_Pendente_ate_Realizado()
    {
        var c = Novo();
        var turno = Guid.NewGuid();

        c.EntrarNaJanela();
        c.RegistrarContato();
        c.RegistrarContato(); // segunda tentativa mantém Contatado
        c.Status.ShouldBe(StatusControle.Contatado);
        c.Agendar(turno);
        c.TurnoId.ShouldBe(turno);
        c.Realizar();

        c.Status.ShouldBe(StatusControle.Realizado);
    }

    [TestMethod]
    public void Turno_cancelado_devolve_o_controle_a_NaJanela_sem_turno()
    {
        var c = Novo(1);
        c.Agendar(Guid.NewGuid());

        c.DesfazerAgendamento();

        c.Status.ShouldBe(StatusControle.NaJanela);
        c.TurnoId.ShouldBeNull();
    }

    [TestMethod]
    public void Cancelar_guarda_o_motivo_so_a_partir_de_Pendente_NaJanela_ou_Contatado()
    {
        var c = Novo();
        c.Cancelar(" Paciente mudou ");
        c.Status.ShouldBe(StatusControle.Cancelado);
        c.MotivoCancelamento.ShouldBe("Paciente mudou");

        var agendado = Novo(1);
        agendado.Agendar(Guid.NewGuid());
        Should.Throw<DomainException>(() => agendado.Cancelar("x")).Codigo.ShouldBe("controle.transicao_invalida");
        Should.Throw<DomainException>(() => c.Cancelar("x")).Codigo.ShouldBe("controle.transicao_invalida");
    }

    [TestMethod]
    public void Transicoes_invalidas_sao_recusadas()
    {
        var pendente = Novo();
        Should.Throw<DomainException>(pendente.RegistrarContato).Codigo.ShouldBe("controle.transicao_invalida");
        Should.Throw<DomainException>(pendente.Realizar).Codigo.ShouldBe("controle.transicao_invalida");
        Should.Throw<DomainException>(pendente.DesfazerAgendamento).Codigo.ShouldBe("controle.transicao_invalida");
        Should.Throw<DomainException>(() => pendente.Agendar(Guid.NewGuid())).Codigo.ShouldBe("controle.nao_vinculavel");

        var janela = Novo(1);
        Should.Throw<DomainException>(janela.EntrarNaJanela).Codigo.ShouldBe("controle.transicao_invalida");
    }
}
