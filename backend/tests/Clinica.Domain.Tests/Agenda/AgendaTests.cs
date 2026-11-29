using Clinica.Domain.Agenda;
using Clinica.Domain.Cadastros;
using Clinica.Domain.Shared;

namespace Clinica.Domain.Tests.Agenda;

[TestClass]
public sealed class TurnoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Inicio = Agora.AddDays(3);

    private static Turno Novo() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Inicio, 30, OrigemTurno.Recepcao, Agora);

    [TestMethod]
    public void Marcacao_cria_turno_agendado_com_fim_e_evento()
    {
        var t = Novo();

        t.Status.ShouldBe(StatusTurno.Agendado);
        t.Fim.ShouldBe(Inicio.AddMinutes(30));
        t.EventosDeDominio.Single().ShouldBeOfType<TurnoAgendado>().TurnoId.ShouldBe(t.Id);
    }

    [TestMethod]
    public void Cancelar_registra_motivo_e_evento_sem_apagar()
    {
        var t = Novo();

        t.Cancelar("  paciente desistiu ", Agora);

        t.Status.ShouldBe(StatusTurno.Cancelado);
        t.CanceladoEm.ShouldBe(Agora);
        t.MotivoCancelamento.ShouldBe("paciente desistiu");
        t.EventosDeDominio.Last().ShouldBeOfType<TurnoCancelado>();
    }

    [TestMethod]
    public void Reprogramar_mantem_o_mesmo_turno_e_recalcula_o_fim()
    {
        var t = Novo();
        var id = t.Id;

        t.Reprogramar(Inicio.AddHours(2), 45);

        t.Id.ShouldBe(id);
        t.Inicio.ShouldBe(Inicio.AddHours(2));
        t.Fim.ShouldBe(Inicio.AddHours(2).AddMinutes(45));
    }

    [TestMethod]
    public void Antecedencia_exata_e_aceita_e_um_minuto_antes_e_recusado()
    {
        var t = Novo(); // começa em Agora + 72 h

        t.ExigirAntecedencia(Agora.AddHours(48), 24); // exatamente 24 h
        var ex = Should.Throw<DomainException>(() => t.ExigirAntecedencia(Agora.AddHours(48).AddMinutes(1), 24));

        ex.Codigo.ShouldBe("turno.antecedencia_insuficiente");
        ex.Message.ShouldContain("clínica");
    }

    [TestMethod]
    public void Antecedencia_zero_so_recusa_turno_ja_iniciado()
    {
        var t = Novo();

        t.ExigirAntecedencia(Inicio, 0);
        Should.Throw<DomainException>(() => t.ExigirAntecedencia(Inicio.AddMinutes(1), 0));
    }

    [TestMethod]
    public void Atendido_registra_evento()
    {
        var t = Novo();

        t.MarcarAtendido(Agora);

        t.Status.ShouldBe(StatusTurno.Atendido);
        t.EventosDeDominio.Last().ShouldBeOfType<TurnoAtendido>();
    }

    [TestMethod]
    [DataRow("cancelado")]
    [DataRow("atendido")]
    public void Transicoes_a_partir_de_status_final_sao_recusadas(string estado)
    {
        var t = Novo();
        if (estado == "cancelado") t.Cancelar(null, Agora); else t.MarcarAtendido(Agora);

        new Action[]
        {
            () => t.Cancelar(null, Agora),
            () => t.Reprogramar(Inicio.AddDays(1), 30),
            () => t.MarcarAtendido(Agora),
        }.ShouldAllBe(a => Should.Throw<DomainException>(a).Codigo == "turno.status_invalido");
    }
}

[TestClass]
public sealed class CalculadoraHorariosTests
{
    // 2026-11-23 é segunda-feira (dia 1).
    private static readonly DateOnly Segunda = new(2026, 11, 23);
    private static readonly DateTime Agora = new(2026, 11, 18, 9, 0, 0);

    private static FaixaAgenda[] Agenda(string inicio = "08:00", string fim = "10:00", int duracao = 30) =>
        [new FaixaAgenda(1, TimeOnly.Parse(inicio), TimeOnly.Parse(fim), duracao)];

    private static string Codigo(Action a) => Should.Throw<DomainException>(a).Codigo;

    [TestMethod]
    public void Slots_descontam_os_ocupados()
    {
        var livres = CalculadoraHorarios.HorariosLivres(Agenda(), Segunda, new HashSet<TimeOnly> { new(8, 30) }, Agora);

        livres.ShouldBe([new TimeOnly(8, 0), new TimeOnly(9, 0), new TimeOnly(9, 30)]);
    }

    [TestMethod]
    public void Ultimo_slot_precisa_caber_inteiro_na_faixa()
    {
        var livres = CalculadoraHorarios.HorariosLivres(Agenda("08:00", "09:45"), Segunda, new HashSet<TimeOnly>(), Agora);

        livres[^1].ShouldBe(new TimeOnly(9, 0)); // 09:30 terminaria às 10:00, depois do fim
    }

    [TestMethod]
    public void Dia_sem_faixa_nao_tem_horarios()
    {
        CalculadoraHorarios.HorariosLivres(Agenda(), Segunda.AddDays(1), new HashSet<TimeOnly>(), Agora).ShouldBeEmpty();
    }

    [TestMethod]
    public void Horarios_do_dia_corrente_que_ja_passaram_nao_sao_oferecidos()
    {
        var hoje = new DateOnly(2026, 11, 23);
        var livres = CalculadoraHorarios.HorariosLivres(Agenda(), hoje, new HashSet<TimeOnly>(), new DateTime(2026, 11, 23, 8, 30, 0));

        livres.ShouldBe([new TimeOnly(9, 0), new TimeOnly(9, 30)]);
    }

    [TestMethod]
    public void Marcacao_valida_devolve_a_duracao_do_slot()
    {
        CalculadoraHorarios.ValidarMarcacao(Agenda(), Segunda.ToDateTime(new TimeOnly(8, 30)), Agora, 2).ShouldBe(30);
    }

    [TestMethod]
    public void Marcacao_fora_da_grade_passada_ou_alem_da_janela_e_recusada()
    {
        Codigo(() => CalculadoraHorarios.ValidarMarcacao(Agenda(), Segunda.ToDateTime(new TimeOnly(8, 10)), Agora, 2)).ShouldBe("turno.horario_invalido");
        Codigo(() => CalculadoraHorarios.ValidarMarcacao(Agenda(), Agora.AddMinutes(-30), Agora, 2)).ShouldBe("turno.no_passado");
        var tresMeses = new DateOnly(2027, 2, 15); // segunda, além de 18/11 + 2 meses
        Codigo(() => CalculadoraHorarios.ValidarMarcacao(Agenda(), tresMeses.ToDateTime(new TimeOnly(8, 0)), Agora, 2)).ShouldBe("turno.fora_da_janela");
    }

    [TestMethod]
    public void Janela_inclui_o_ultimo_dia_e_respeita_o_parametro()
    {
        var hoje = new DateOnly(2026, 11, 18);

        Should.NotThrow(() => CalculadoraHorarios.ValidarJanela(new DateOnly(2027, 1, 18), hoje, 2));
        Codigo(() => CalculadoraHorarios.ValidarJanela(new DateOnly(2027, 1, 19), hoje, 2)).ShouldBe("turno.fora_da_janela");
        Should.NotThrow(() => CalculadoraHorarios.ValidarJanela(new DateOnly(2027, 1, 19), hoje, 3));
    }
}
