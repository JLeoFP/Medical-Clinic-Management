using Clinica.Application.Common;
using Microsoft.Extensions.Time.Testing;

namespace Clinica.Application.Tests.Common;

[TestClass]
public sealed class RelogioClinicaTests
{
    [TestMethod]
    public void Converte_utc_para_sao_paulo()
    {
        var relogio = new FakeTimeProvider(new DateTimeOffset(2026, 11, 18, 2, 30, 0, TimeSpan.Zero));
        var clinica = new RelogioClinica(relogio);

        clinica.Agora.Offset.ShouldBe(TimeSpan.FromHours(-3));
        clinica.Hoje.ShouldBe(new DateOnly(2026, 11, 17)); // 23:30 do dia anterior em Brasília
    }

    [TestMethod]
    public void Converte_hora_local_para_utc_e_de_volta_com_o_deslocamento_da_clinica()
    {
        var utc = RelogioClinica.ParaUtc(new DateTime(2026, 11, 23, 23, 30, 0));

        utc.ShouldBe(new DateTimeOffset(2026, 11, 24, 2, 30, 0, TimeSpan.Zero)); // 23:30 -03:00 já é o dia seguinte em UTC
        RelogioClinica.ParaLocal(utc).DateTime.ShouldBe(new DateTime(2026, 11, 23, 23, 30, 0));
    }

    [TestMethod]
    public void Evento_publicado_usa_o_tipo_concreto_do_evento()
    {
        var evento = new Clinica.Domain.Agenda.TurnoCancelado(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        EventoPublicado.De(evento).ShouldBeOfType<EventoPublicado<Clinica.Domain.Agenda.TurnoCancelado>>().Evento.ShouldBe(evento);
    }
}
