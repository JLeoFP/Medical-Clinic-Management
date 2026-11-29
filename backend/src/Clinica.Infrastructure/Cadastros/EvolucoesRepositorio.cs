using Clinica.Application.Prontuario;
using Clinica.Domain.Prontuario;
using Clinica.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Infrastructure.Cadastros;

/// <summary>Repositório de evoluções sobre o <see cref="ClinicaDbContext"/> do escopo.</summary>
public sealed class EvolucoesRepositorio(ClinicaDbContext db) : IEvolucoes
{
    /// <inheritdoc />
    public Task<Evolucao?> ObterAsync(Guid id, CancellationToken ct) => db.Evolucoes.FirstOrDefaultAsync(e => e.Id == id, ct);

    /// <inheritdoc />
    public void Adicionar(Evolucao evolucao) => db.Evolucoes.Add(evolucao);

    /// <inheritdoc />
    public async Task<IReadOnlyList<EvolucaoDto>> ListarAsync(Guid pacienteId, CancellationToken ct) =>
        await (from e in db.Evolucoes.AsNoTracking()
               where e.PacienteId == pacienteId
               join m in db.Medicos on e.MedicoId equals m.Id
               orderby e.DataAtendimento, e.Id
               select new EvolucaoDto(
                   e.Id, e.TurnoId, e.DataAtendimento, m.Id, m.Nome, e.Motivo, e.Observacoes, e.Medicamentos, e.Indicacoes, e.Versao)).ToListAsync(ct);

    /// <inheritdoc />
    public void InformarVersao(Evolucao evolucao, uint versao) => db.Entry(evolucao).Property(e => e.Versao).OriginalValue = versao;
}
