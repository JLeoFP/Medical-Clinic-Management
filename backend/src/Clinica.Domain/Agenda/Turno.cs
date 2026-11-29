using Clinica.Domain.Auditoria;
using Clinica.Domain.Shared;

namespace Clinica.Domain.Agenda;

/// <summary>Situação do turno (<c>Agendado → Cancelado | Atendido</c>).</summary>
public enum StatusTurno
{
    /// <summary>Marcado e ainda não realizado.</summary>
    Agendado,

    /// <summary>Cancelado; o registro permanece e o horário fica livre.</summary>
    Cancelado,

    /// <summary>Realizado.</summary>
    Atendido,
}

/// <summary>Canal em que o turno foi marcado.</summary>
public enum OrigemTurno
{
    /// <summary>Recepção ou Administrador.</summary>
    Recepcao,

    /// <summary>Portal do paciente (Fase 2).</summary>
    Portal,
}

/// <summary>
/// Evento: turno marcado. Publicado na mesma transação, antes do commit, para a change 1d (controles futuros) reagir de forma atômica.
/// </summary>
/// <param name="TurnoId">Turno marcado.</param>
/// <param name="PacienteId">Paciente do turno.</param>
/// <param name="MedicoId">Médico do turno.</param>
/// <param name="Inicio">Início (UTC).</param>
/// <param name="OcorridoEm">Instante UTC do evento.</param>
/// <param name="ControleId">Controle futuro que a Recepção quer vincular ao turno (opcional, RF-13).</param>
public sealed record TurnoAgendado(
    Guid TurnoId, Guid PacienteId, Guid MedicoId, DateTimeOffset Inicio, DateTimeOffset OcorridoEm, Guid? ControleId = null) : IDomainEvent;

/// <summary>Evento: turno cancelado (mesma transação, antes do commit).</summary>
/// <param name="TurnoId">Turno cancelado.</param>
/// <param name="PacienteId">Paciente do turno.</param>
/// <param name="MedicoId">Médico do turno.</param>
/// <param name="OcorridoEm">Instante UTC do evento.</param>
public sealed record TurnoCancelado(Guid TurnoId, Guid PacienteId, Guid MedicoId, DateTimeOffset OcorridoEm) : IDomainEvent;

/// <summary>Evento: turno atendido; disparado pela change 1d (mesma transação, antes do commit).</summary>
/// <param name="TurnoId">Turno atendido.</param>
/// <param name="PacienteId">Paciente do turno.</param>
/// <param name="MedicoId">Médico do turno.</param>
/// <param name="OcorridoEm">Instante UTC do evento.</param>
public sealed record TurnoAtendido(Guid TurnoId, Guid PacienteId, Guid MedicoId, DateTimeOffset OcorridoEm) : IDomainEvent;

/// <summary>Turno de um paciente com um médico (RF-17 a RF-20, CMP-04).</summary>
public sealed class Turno : AggregateRoot, IAuditavel
{
    /// <summary>Tamanho máximo do motivo de cancelamento.</summary>
    public const int MotivoMaximo = 250;

    /// <summary>Paciente atendido.</summary>
    public Guid PacienteId { get; private set; }

    /// <summary>Médico responsável.</summary>
    public Guid MedicoId { get; private set; }

    /// <summary>Tipo de atendimento (RF-20).</summary>
    public Guid TipoAtendimentoId { get; private set; }

    /// <summary>Início, em UTC.</summary>
    public DateTimeOffset Inicio { get; private set; }

    /// <summary>Fim, em UTC: início mais a duração da faixa.</summary>
    public DateTimeOffset Fim { get; private set; }

    /// <summary>Situação atual.</summary>
    public StatusTurno Status { get; private set; }

    /// <summary>Canal de marcação.</summary>
    public OrigemTurno Origem { get; private set; }

    /// <summary>Instante UTC do cancelamento, quando cancelado.</summary>
    public DateTimeOffset? CanceladoEm { get; private set; }

    /// <summary>Motivo informado no cancelamento (opcional).</summary>
    public string? MotivoCancelamento { get; private set; }

    /// <summary>Versão da linha (<c>xmin</c>) para concorrência otimista (DT-14); válida só após a leitura.</summary>
    public uint Versao { get; private set; }

    /// <summary>Construtor para o EF Core.</summary>
    private Turno() { }

    /// <summary>Marca um turno <see cref="StatusTurno.Agendado"/> e registra <see cref="TurnoAgendado"/>.</summary>
    /// <param name="pacienteId">Paciente.</param>
    /// <param name="medicoId">Médico.</param>
    /// <param name="tipoAtendimentoId">Tipo de atendimento.</param>
    /// <param name="inicio">Início do turno.</param>
    /// <param name="duracaoMin">Duração da faixa da agenda, em minutos.</param>
    /// <param name="origem">Canal de marcação.</param>
    /// <param name="agora">Instante atual (UTC).</param>
    /// <param name="controleId">Controle futuro a vincular, quando a Recepção o informa; só viaja no evento, o turno não o guarda.</param>
    public Turno(
        Guid pacienteId, Guid medicoId, Guid tipoAtendimentoId, DateTimeOffset inicio, int duracaoMin, OrigemTurno origem, DateTimeOffset agora,
        Guid? controleId = null)
    {
        (PacienteId, MedicoId, TipoAtendimentoId, Origem, Status) = (pacienteId, medicoId, tipoAtendimentoId, origem, StatusTurno.Agendado);
        DefinirHorario(inicio, duracaoMin);
        Registrar(new TurnoAgendado(Id, PacienteId, MedicoId, Inicio, agora, controleId));
    }

    /// <summary>Move o mesmo turno para outro horário (mantém o vínculo com o controle da 1d).</summary>
    /// <exception cref="DomainException"><c>turno.status_invalido</c> quando o turno não está agendado.</exception>
    public void Reprogramar(DateTimeOffset novoInicio, int duracaoMin)
    {
        ExigirAgendado();
        DefinirHorario(novoInicio, duracaoMin);
    }

    /// <summary>Cancela o turno sem apagá-lo e registra <see cref="TurnoCancelado"/>.</summary>
    /// <exception cref="DomainException"><c>turno.status_invalido</c> quando o turno não está agendado.</exception>
    public void Cancelar(string? motivo, DateTimeOffset agora)
    {
        ExigirAgendado();
        (Status, CanceladoEm, MotivoCancelamento) = (StatusTurno.Cancelado, agora, string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim());
        Registrar(new TurnoCancelado(Id, PacienteId, MedicoId, agora));
    }

    /// <summary>Marca o turno como realizado e registra <see cref="TurnoAtendido"/>.</summary>
    /// <exception cref="DomainException"><c>turno.status_invalido</c> quando o turno não está agendado.</exception>
    public void MarcarAtendido(DateTimeOffset agora)
    {
        ExigirAgendado();
        Status = StatusTurno.Atendido;
        Registrar(new TurnoAtendido(Id, PacienteId, MedicoId, agora));
    }

    /// <summary>
    /// Exige turno agendado e início atual a pelo menos <paramref name="horas"/> de <paramref name="agora"/> (RN-08); o limite é inclusivo.
    /// A situação é verificada antes, para um turno já cancelado ou atendido responder <c>turno.status_invalido</c>.
    /// </summary>
    /// <exception cref="DomainException"><c>turno.status_invalido</c> ou <c>turno.antecedencia_insuficiente</c>.</exception>
    public void ExigirAntecedencia(DateTimeOffset agora, int horas)
    {
        ExigirAgendado();
        if (Inicio - agora < TimeSpan.FromHours(horas))
        {
            throw new DomainException(
                "turno.antecedencia_insuficiente",
                $"Só é possível alterar o turno com {horas} h de antecedência. Entre em contato com a clínica.");
        }
    }

    private void DefinirHorario(DateTimeOffset inicio, int duracaoMin) =>
        (Inicio, Fim) = (inicio.ToUniversalTime(), inicio.ToUniversalTime().AddMinutes(duracaoMin));

    private void ExigirAgendado()
    {
        if (Status != StatusTurno.Agendado)
        {
            throw new DomainException("turno.status_invalido", "A operação não é permitida no status atual do turno.");
        }
    }
}
