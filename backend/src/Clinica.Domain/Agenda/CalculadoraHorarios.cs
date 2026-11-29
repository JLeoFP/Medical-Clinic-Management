using Clinica.Domain.Cadastros;
using Clinica.Domain.Shared;

namespace Clinica.Domain.Agenda;

/// <summary>
/// Serviço de domínio puro: gera os slots da agenda semanal e valida janela, grade e passado (RF-17, RN-01, DT-26).
/// Todas as datas e horas são locais (<c>America/Sao_Paulo</c>); quem chama converte de/para UTC.
/// </summary>
public static class CalculadoraHorarios
{
    /// <summary>Slots livres do dia: cada faixa do dia da semana, só slots inteiros, sem os ocupados e sem horários já passados.</summary>
    /// <param name="agenda">Faixas semanais do médico.</param>
    /// <param name="data">Data local consultada.</param>
    /// <param name="ocupados">Horários locais com turno não cancelado.</param>
    /// <param name="agora">Instante atual no fuso da clínica.</param>
    public static IReadOnlyList<TimeOnly> HorariosLivres(IEnumerable<FaixaAgenda> agenda, DateOnly data, IReadOnlySet<TimeOnly> ocupados, DateTime agora) =>
        [.. Slots(agenda, data).Select(s => s.Hora).Where(h => !ocupados.Contains(h) && data.ToDateTime(h) > agora).Order()];

    /// <summary>
    /// Valida uma marcação ou reprogramação e devolve a duração do slot.
    /// </summary>
    /// <param name="agenda">Faixas semanais do médico.</param>
    /// <param name="inicio">Início local pretendido.</param>
    /// <param name="agora">Instante atual no fuso da clínica.</param>
    /// <param name="janelaMeses">Janela de agenda aberta, em meses (parâmetro da clínica).</param>
    /// <exception cref="DomainException"><c>turno.no_passado</c>, <c>turno.fora_da_janela</c> ou <c>turno.horario_invalido</c>.</exception>
    public static int ValidarMarcacao(IEnumerable<FaixaAgenda> agenda, DateTime inicio, DateTime agora, int janelaMeses)
    {
        if (inicio <= agora)
        {
            throw new DomainException("turno.no_passado", "O horário escolhido já passou.");
        }

        ValidarJanela(DateOnly.FromDateTime(inicio), DateOnly.FromDateTime(agora), janelaMeses);
        var data = DateOnly.FromDateTime(inicio);
        var hora = TimeOnly.FromDateTime(inicio);
        var slot = Slots(agenda, data).FirstOrDefault(s => s.Hora == hora);
        return slot.Duracao > 0
            ? slot.Duracao
            : throw new DomainException("turno.horario_invalido", "O horário não coincide com a agenda do médico.");
    }

    /// <summary>A data só pode ir até <paramref name="hoje"/> mais a janela (o último dia da janela é válido).</summary>
    /// <exception cref="DomainException"><c>turno.fora_da_janela</c> quando a data passa do limite.</exception>
    public static void ValidarJanela(DateOnly data, DateOnly hoje, int janelaMeses)
    {
        if (data > hoje.AddMonths(janelaMeses))
        {
            throw new DomainException("turno.fora_da_janela", "A data está além da janela de agenda aberta.");
        }
    }

    private static IEnumerable<(TimeOnly Hora, int Duracao)> Slots(IEnumerable<FaixaAgenda> agenda, DateOnly data)
    {
        foreach (var faixa in agenda.Where(f => f.DiaSemana == (int)data.DayOfWeek))
        {
            var fim = (int)faixa.HoraFim.ToTimeSpan().TotalMinutes;
            for (var m = (int)faixa.HoraInicio.ToTimeSpan().TotalMinutes; m + faixa.DuracaoTurnoMin <= fim; m += faixa.DuracaoTurnoMin)
            {
                yield return (TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(m)), faixa.DuracaoTurnoMin);
            }
        }
    }
}
