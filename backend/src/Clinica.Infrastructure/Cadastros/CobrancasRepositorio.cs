using Clinica.Application.Cobrancas;
using Clinica.Domain.Cobrancas;
using Clinica.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Infrastructure.Cadastros;

/// <summary>Repositório de cobranças sobre o <see cref="ClinicaDbContext"/> do escopo; sem exclusão (RN-11).</summary>
public sealed class CobrancasRepositorio(ClinicaDbContext db) : ICobrancas
{
    /// <inheritdoc />
    public Task<Cobranca?> ObterAsync(Guid id, CancellationToken ct) => db.Cobrancas.FirstOrDefaultAsync(c => c.Id == id, ct);

    /// <inheritdoc />
    public void Adicionar(Cobranca cobranca) => db.Cobrancas.Add(cobranca);

    /// <inheritdoc />
    public Task<bool> ExisteAtivaAsync(Guid turnoId, CancellationToken ct) => db.Cobrancas.AnyAsync(c => c.TurnoId == turnoId && !c.Estornada, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Cobranca>> RegistradasEmAsync(DateTimeOffset de, DateTimeOffset ate, CancellationToken ct) =>
        await db.Cobrancas.Where(c => c.RegistradaEm >= de && c.RegistradaEm < ate).ToListAsync(ct);

    /// <inheritdoc />
    public Task<decimal> TotalEstornadoEmAsync(DateTimeOffset de, DateTimeOffset ate, CancellationToken ct) =>
        db.Cobrancas.Where(c => c.Estornada && c.EstornadaEm >= de && c.EstornadaEm < ate).SumAsync(c => c.ValorFinal, ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<CobrancaDto>> ListarAsync(DateTimeOffset de, DateTimeOffset ate, CancellationToken ct) =>
        ComNomesAsync(db.Cobrancas.AsNoTracking().Where(c => c.RegistradaEm >= de && c.RegistradaEm < ate), ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<CobrancaDto>> ListarDosTurnosAsync(DateTimeOffset de, DateTimeOffset ate, CancellationToken ct) =>
        ComNomesAsync(
            db.Cobrancas.AsNoTracking().Where(c => db.Turnos.Any(t => t.Id == c.TurnoId && t.Inicio >= de && t.Inicio < ate)), ct);

    private async Task<IReadOnlyList<CobrancaDto>> ComNomesAsync(IQueryable<Cobranca> origem, CancellationToken ct) =>
        await (from c in origem
               join p in db.Pacientes on c.PacienteId equals p.Id
               join m in db.Medicos on c.MedicoId equals m.Id
               join a in db.TiposAtendimento on c.TipoAtendimentoId equals a.Id
               join f in db.Users on c.FuncionarioId equals f.Id
               from e in db.Users.Where(u => u.Id == c.EstornadaPor).DefaultIfEmpty()
               orderby c.RegistradaEm, c.Id
               select new CobrancaDto(
                   c.Id, c.TurnoId, p.Nome + " " + p.Sobrenome, m.Nome, a.Nome, c.MeioPagamento.ToString(), c.ValorBruto, c.PercentualDesconto,
                   c.Desconto, c.ValorFinal, c.RegistradaEm, f.Nome, c.Estornada, c.EstornadaEm, e == null ? null : e.Nome, c.JustificativaEstorno))
            .ToListAsync(ct);
}

/// <summary>Repositório de fechamentos de caixa.</summary>
public sealed class CaixaRepositorio(ClinicaDbContext db) : ICaixa
{
    // Chave do advisory lock = base fixa do caixa + número do dia; não há outro uso de advisory lock no projeto.
    private const long BaseChaveLock = 0x0CA1_7A00_0000_0000;

    /// <inheritdoc />
    public Task BloquearDataAsync(DateOnly data, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({BaseChaveLock + data.DayNumber})", ct);

    /// <inheritdoc />
    public Task<bool> FechadoAsync(DateOnly data, CancellationToken ct) => db.FechamentosCaixa.AnyAsync(f => f.Data == data, ct);

    /// <inheritdoc />
    public Task<FechamentoCaixaDto?> ObterAsync(DateOnly data, CancellationToken ct) =>
        (from f in db.FechamentosCaixa.AsNoTracking()
         where f.Data == data
         join u in db.Users on f.FuncionarioId equals u.Id
         select new FechamentoCaixaDto(
             f.Data, f.TotalDinheiro, f.TotalCredito, f.TotalDebito, f.TotalDescontos, f.TotalEstornos, f.TotalGeral, f.QuantidadeCobrancas,
             u.Nome, f.FechadoEm)).FirstOrDefaultAsync(ct);

    /// <inheritdoc />
    public void Adicionar(FechamentoCaixa fechamento) => db.FechamentosCaixa.Add(fechamento);

    /// <inheritdoc />
    public async Task<string> NomeDoUsuarioAsync(Guid usuarioId, CancellationToken ct) =>
        await db.Users.Where(u => u.Id == usuarioId).Select(u => u.Nome).FirstOrDefaultAsync(ct) ?? string.Empty;
}
