using Clinica.Application.Controles;
using Clinica.Domain.Controles;
using Clinica.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Infrastructure.Cadastros;

/// <summary>Repositório de controles futuros e tentativas de contato sobre o <see cref="ClinicaDbContext"/> do escopo.</summary>
public sealed class ControlesRepositorio(ClinicaDbContext db) : IControles
{
    private static readonly StatusControle[] Trabalhaveis = [StatusControle.NaJanela, StatusControle.Contatado];
    private static readonly StatusControle[] Ativos = [StatusControle.Pendente, StatusControle.NaJanela, StatusControle.Contatado, StatusControle.Agendado];

    /// <inheritdoc />
    public Task<ControleFuturo?> ObterAsync(Guid id, CancellationToken ct) => db.Controles.FirstOrDefaultAsync(c => c.Id == id, ct);

    /// <inheritdoc />
    public Task<ControleFuturo?> ObterPorTurnoAsync(Guid turnoId, CancellationToken ct) => db.Controles.FirstOrDefaultAsync(c => c.TurnoId == turnoId, ct);

    /// <inheritdoc />
    public Task<ControleFuturo?> ObterElegivelAsync(Guid pacienteId, Guid medicoId, CancellationToken ct) =>
        db.Controles.Where(c => c.PacienteId == pacienteId && c.MedicoId == medicoId && Trabalhaveis.Contains(c.Status))
            .OrderBy(c => c.DataPrevista).ThenBy(c => c.Id).FirstOrDefaultAsync(ct);

    /// <inheritdoc />
    public void Adicionar(ControleFuturo controle) => db.Controles.Add(controle);

    /// <inheritdoc />
    public void Adicionar(TentativaContato tentativa) => db.TentativasContato.Add(tentativa);

    /// <inheritdoc />
    public Task<ProximoControlePacienteDto?> ProximoDoPacienteAsync(Guid pacienteId, CancellationToken ct) =>
        db.Controles.AsNoTracking().Where(c => c.PacienteId == pacienteId && Ativos.Contains(c.Status))
            .OrderBy(c => c.DataPrevista).ThenBy(c => c.Id)
            .Select(c => new ProximoControlePacienteDto(c.DataPrevista, c.Status.ToString())).FirstOrDefaultAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ItemListaTrabalhoDto>> ListaTrabalhoAsync(DateOnly hoje, CancellationToken ct) =>
        await (from c in db.Controles.AsNoTracking()
               where Trabalhaveis.Contains(c.Status) && c.TurnoId == null
               join p in db.Pacientes on c.PacienteId equals p.Id
               join m in db.Medicos on c.MedicoId equals m.Id
               orderby c.DataPrevista, c.Id
               select new ItemListaTrabalhoDto(
                   c.Id, p.Id, p.Nome + " " + p.Sobrenome, m.Id, m.Nome, c.DataPrevista, c.Status.ToString(), c.DataPrevista < hoje,
                   p.Telefone, p.Email, p.TelefoneFamiliar, db.TentativasContato.Count(t => t.ControleId == c.Id))).ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IndicadoresControlesDto> IndicadoresAsync(DateOnly hoje, CancellationToken ct) =>
        await db.Controles.AsNoTracking().GroupBy(_ => 1).Select(g => new IndicadoresControlesDto(
                g.Count(c => c.Status == StatusControle.NaJanela),
                g.Count(c => c.Status == StatusControle.Contatado),
                g.Count(c => c.Status == StatusControle.Agendado),
                g.Count(c => Trabalhaveis.Contains(c.Status) && c.DataPrevista < hoje)))
            .FirstOrDefaultAsync(ct) ?? new(0, 0, 0, 0);

    /// <inheritdoc />
    public async Task<(IReadOnlyList<ControleDto> Itens, int Total)> ListarAsync(FiltroControles f, int pagina, int tamanho, CancellationToken ct)
    {
        var consulta = db.Controles.AsNoTracking().Where(c =>
            (f.MedicoId == null || c.MedicoId == f.MedicoId) && (f.Status == null || c.Status == f.Status)
            && (f.De == null || c.DataPrevista >= f.De) && (f.Ate == null || c.DataPrevista <= f.Ate));
        var total = await consulta.CountAsync(ct);
        var itens = await (from c in consulta
                           join p in db.Pacientes on c.PacienteId equals p.Id
                           join m in db.Medicos on c.MedicoId equals m.Id
                           orderby c.DataPrevista, c.Id
                           select new ControleDto(
                               c.Id, p.Id, p.Nome + " " + p.Sobrenome, m.Id, m.Nome, c.DataPrevista, c.Status.ToString(), c.TurnoId, c.MotivoCancelamento))
            .Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync(ct);
        return (itens, total);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TentativaContatoDto>> TentativasAsync(Guid controleId, CancellationToken ct) =>
        await (from t in db.TentativasContato.AsNoTracking()
               where t.ControleId == controleId
               join u in db.Users on t.FuncionarioId equals u.Id
               orderby t.RealizadaEm, t.Id
               select new TentativaContatoDto(t.Id, t.RealizadaEm, u.Nome, t.Canal.ToString(), t.Resultado.ToString(), t.Observacao)).ToListAsync(ct);
}
