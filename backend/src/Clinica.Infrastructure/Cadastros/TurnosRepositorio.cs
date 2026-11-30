using Clinica.Application.Agenda;
using Clinica.Domain.Agenda;
using Clinica.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Infrastructure.Cadastros;

/// <summary>Repositório de turnos sobre o <see cref="ClinicaDbContext"/> do escopo.</summary>
public sealed class TurnosRepositorio(ClinicaDbContext db) : ITurnos
{
    /// <inheritdoc />
    public Task<Turno?> ObterAsync(Guid id, CancellationToken ct) => db.Turnos.FirstOrDefaultAsync(t => t.Id == id, ct);

    /// <inheritdoc />
    public Task BloquearAsync(Guid id, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT 1 FROM clinica.turnos WHERE id = {id} FOR UPDATE", ct);

    /// <inheritdoc />
    public void Adicionar(Turno turno) => db.Turnos.Add(turno);

    /// <inheritdoc />
    public Task<bool> HorarioOcupadoAsync(Guid medicoId, DateTimeOffset inicio, Guid? excetoId, CancellationToken ct) =>
        db.Turnos.AnyAsync(t => t.MedicoId == medicoId && t.Inicio == inicio && t.Status != StatusTurno.Cancelado && t.Id != excetoId, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<DateTimeOffset>> InicioDosOcupadosAsync(Guid medicoId, DateTimeOffset de, DateTimeOffset ate, CancellationToken ct) =>
        await db.Turnos.AsNoTracking()
            .Where(t => t.MedicoId == medicoId && t.Status != StatusTurno.Cancelado && t.Inicio >= de && t.Inicio < ate)
            .Select(t => t.Inicio).ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<TurnoDto>> ListarAsync(DateTimeOffset de, DateTimeOffset ate, Guid? medicoId, CancellationToken ct) =>
        await (from t in db.Turnos.AsNoTracking()
               where t.Inicio >= de && t.Inicio < ate && (medicoId == null || t.MedicoId == medicoId)
               join p in db.Pacientes on t.PacienteId equals p.Id
               join m in db.Medicos on t.MedicoId equals m.Id
               join a in db.TiposAtendimento on t.TipoAtendimentoId equals a.Id
               orderby t.Inicio, t.Id
               select new TurnoDto(
                   t.Id, p.Id, p.Nome + " " + p.Sobrenome, m.Id, m.Nome, a.Id, a.Nome,
                   t.Inicio, t.Fim, t.Status.ToString(), t.Origem.ToString(), t.MotivoCancelamento, t.Versao)).ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<TurnoPortalDto>> ListarPorPacienteAsync(Guid pacienteId, CancellationToken ct) =>
        await (from t in db.Turnos.AsNoTracking()
               where t.PacienteId == pacienteId
               join m in db.Medicos on t.MedicoId equals m.Id
               join a in db.TiposAtendimento on t.TipoAtendimentoId equals a.Id
               orderby t.Inicio, t.Id
               select new TurnoPortalDto(
                   t.Id, m.Id, m.Nome, a.Nome, t.Inicio, t.Fim, t.Status.ToString(), t.Origem.ToString(), false)).ToListAsync(ct);

    /// <inheritdoc />
    public void InformarVersao(Turno turno, uint versao) => db.Entry(turno).Property(t => t.Versao).OriginalValue = versao;
}
