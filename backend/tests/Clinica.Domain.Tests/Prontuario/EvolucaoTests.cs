using Clinica.Domain.Agenda;
using Clinica.Domain.Prontuario;
using Clinica.Domain.Shared;

namespace Clinica.Domain.Tests.Prontuario;

[TestClass]
public sealed class EvolucaoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 18, 12, 0, 0, TimeSpan.Zero);

    private static Turno NovoTurno(Guid paciente, Guid medico) =>
        new(paciente, medico, Guid.NewGuid(), Agora.AddDays(1), 30, OrigemTurno.Recepcao, Agora);

    [TestMethod]
    public void Evolucao_sem_turno_guarda_o_conteudo_aparado()
    {
        var e = new Evolucao(Guid.NewGuid(), Guid.NewGuid(), null, "  Controle ", " ", "Losartana", null, Agora);

        e.TurnoId.ShouldBeNull();
        e.Motivo.ShouldBe("Controle");
        e.Observacoes.ShouldBeNull();
        e.Medicamentos.ShouldBe("Losartana");
        e.DataAtendimento.ShouldBe(Agora);
    }

    [TestMethod]
    public void Evolucao_vinculada_marca_o_turno_como_atendido()
    {
        var (p, m) = (Guid.NewGuid(), Guid.NewGuid());
        var turno = NovoTurno(p, m);

        var e = new Evolucao(p, m, turno, "Consulta", null, null, null, Agora);

        e.TurnoId.ShouldBe(turno.Id);
        turno.Status.ShouldBe(StatusTurno.Atendido);
        turno.EventosDeDominio.Last().ShouldBeOfType<TurnoAtendido>();
    }

    [TestMethod]
    public void Turno_de_outro_paciente_ou_medico_e_recusado_sem_alterar_o_turno()
    {
        var (p, m) = (Guid.NewGuid(), Guid.NewGuid());
        var turno = NovoTurno(p, m);

        Should.Throw<DomainException>(() => new Evolucao(Guid.NewGuid(), m, turno, "x", null, null, null, Agora)).Codigo.ShouldBe("evolucao.turno_invalido");
        Should.Throw<DomainException>(() => new Evolucao(p, Guid.NewGuid(), turno, "x", null, null, null, Agora)).Codigo.ShouldBe("evolucao.turno_invalido");
        turno.Status.ShouldBe(StatusTurno.Agendado);
    }

    [TestMethod]
    public void Turno_ja_atendido_ou_cancelado_e_recusado()
    {
        var (p, m) = (Guid.NewGuid(), Guid.NewGuid());
        var atendido = NovoTurno(p, m);
        atendido.MarcarAtendido(Agora);
        var cancelado = NovoTurno(p, m);
        cancelado.Cancelar(null, Agora);

        Should.Throw<DomainException>(() => new Evolucao(p, m, atendido, "x", null, null, null, Agora)).Codigo.ShouldBe("evolucao.turno_invalido");
        Should.Throw<DomainException>(() => new Evolucao(p, m, cancelado, "x", null, null, null, Agora)).Codigo.ShouldBe("evolucao.turno_invalido");
    }

    [TestMethod]
    public void Corrigir_substitui_o_conteudo_e_mantem_autor_e_data()
    {
        var (p, m) = (Guid.NewGuid(), Guid.NewGuid());
        var e = new Evolucao(p, m, null, "Motivo", "obs", null, null, Agora);

        e.Corrigir(" Novo motivo ", "outra obs", "Med", "Dieta");

        (e.Motivo, e.Observacoes, e.Medicamentos, e.Indicacoes).ShouldBe(("Novo motivo", "outra obs", "Med", "Dieta"));
        (e.PacienteId, e.MedicoId, e.DataAtendimento).ShouldBe((p, m, Agora));
    }
}
