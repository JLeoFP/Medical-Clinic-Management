using Clinica.Domain.Agenda;
using Clinica.Domain.Auditoria;
using Clinica.Domain.Shared;

namespace Clinica.Domain.Prontuario;

/// <summary>Evolução clínica de um paciente registrada por um médico (RF-04, CMP-03). Nunca é excluída (DT-15).</summary>
public sealed class Evolucao : AggregateRoot, IAuditavel
{
    /// <summary>Tamanho máximo do motivo (igual ao dos demais textos, varchar(4000)).</summary>
    public const int MotivoMaximo = 4000;

    /// <summary>Tamanho máximo de observações, medicamentos e indicações.</summary>
    public const int TextoMaximo = 4000;

    /// <summary>Paciente atendido.</summary>
    public Guid PacienteId { get; private set; }

    /// <summary>Médico autor da evolução.</summary>
    public Guid MedicoId { get; private set; }

    /// <summary>Turno atendido, quando a evolução está vinculada a um (no máximo uma evolução por turno).</summary>
    public Guid? TurnoId { get; private set; }

    /// <summary>Instante UTC do atendimento.</summary>
    public DateTimeOffset DataAtendimento { get; private set; }

    /// <summary>Motivo da consulta (obrigatório).</summary>
    public string Motivo { get; private set; } = string.Empty;

    /// <summary>Observações clínicas.</summary>
    public string? Observacoes { get; private set; }

    /// <summary>Medicamentos prescritos.</summary>
    public string? Medicamentos { get; private set; }

    /// <summary>Indicações ao paciente.</summary>
    public string? Indicacoes { get; private set; }

    /// <summary>Versão da linha (<c>xmin</c>) para concorrência otimista (DT-14); válida só após a leitura.</summary>
    public uint Versao { get; private set; }

    /// <summary>Construtor para o EF Core.</summary>
    private Evolucao() { }

    /// <summary>
    /// Cria a evolução. Quando há <paramref name="turno"/>, ele deve ser do mesmo paciente e médico e estar
    /// <see cref="StatusTurno.Agendado"/>; é então marcado como <see cref="StatusTurno.Atendido"/> (evento <see cref="TurnoAtendido"/>).
    /// </summary>
    /// <exception cref="DomainException"><c>evolucao.turno_invalido</c> quando o turno não atende às condições.</exception>
    public Evolucao(
        Guid pacienteId, Guid medicoId, Turno? turno, string motivo, string? observacoes, string? medicamentos, string? indicacoes, DateTimeOffset agora)
    {
        if (turno is not null)
        {
            if (turno.PacienteId != pacienteId || turno.MedicoId != medicoId || turno.Status != StatusTurno.Agendado)
            {
                throw new DomainException("evolucao.turno_invalido", "O turno informado não é um turno agendado deste paciente e médico.");
            }

            turno.MarcarAtendido(agora);
            TurnoId = turno.Id;
        }

        (PacienteId, MedicoId, DataAtendimento) = (pacienteId, medicoId, agora);
        Preencher(motivo, observacoes, medicamentos, indicacoes);
    }

    /// <summary>Corrige o conteúdo clínico; a auditoria guarda os valores anteriores (DT-19).</summary>
    public void Corrigir(string motivo, string? observacoes, string? medicamentos, string? indicacoes) =>
        Preencher(motivo, observacoes, medicamentos, indicacoes);

    private void Preencher(string motivo, string? observacoes, string? medicamentos, string? indicacoes) =>
        (Motivo, Observacoes, Medicamentos, Indicacoes) = (motivo.Trim(), Limpar(observacoes), Limpar(medicamentos), Limpar(indicacoes));

    private static string? Limpar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
