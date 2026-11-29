using System.Globalization;
using Clinica.Application.Cadastros;
using Clinica.Domain.Cadastros;
using Clinica.Domain.Configuracao;
using Clinica.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Clinica.Infrastructure.Cadastros;

/// <summary>Repositório de médicos sobre o <see cref="ClinicaDbContext"/> do escopo.</summary>
public sealed class MedicosRepositorio(ClinicaDbContext db) : IMedicos
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<Medico>> ListarAsync(bool incluirInativos, CancellationToken ct) =>
        await db.Medicos.AsNoTracking().Where(m => incluirInativos || m.Ativo).OrderBy(m => m.Nome).ToListAsync(ct);

    /// <inheritdoc />
    public Task<Medico?> ObterAsync(Guid id, bool comAgenda, CancellationToken ct) =>
        (comAgenda ? db.Medicos.Include(m => m.Agenda) : db.Medicos.AsQueryable()).FirstOrDefaultAsync(m => m.Id == id, ct);

    /// <inheritdoc />
    public Task<Medico?> ObterPorUsuarioAsync(Guid usuarioId, CancellationToken ct) =>
        db.Medicos.AsNoTracking().FirstOrDefaultAsync(m => m.UsuarioId == usuarioId, ct);

    /// <inheritdoc />
    public void Adicionar(Medico medico) => db.Medicos.Add(medico);

    /// <inheritdoc />
    public Task<bool> RegistroEmUsoAsync(string registro, Guid? excetoId, CancellationToken ct) =>
        db.Medicos.AnyAsync(m => m.RegistroProfissional == registro && m.Id != excetoId, ct);

    /// <inheritdoc />
    public Task<bool> UsuarioVinculadoAsync(Guid usuarioId, CancellationToken ct) =>
        db.Medicos.AnyAsync(m => m.UsuarioId == usuarioId, ct);

    /// <inheritdoc />
    public void InformarVersao(Medico medico, uint versao) => db.Entry(medico).Property(m => m.Versao).OriginalValue = versao;
}

/// <summary>Repositório de tipos de atendimento sobre o <see cref="ClinicaDbContext"/> do escopo.</summary>
public sealed class TiposAtendimentoRepositorio(ClinicaDbContext db) : ITiposAtendimento
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<TipoAtendimento>> ListarAsync(bool incluirInativos, CancellationToken ct) =>
        await db.TiposAtendimento.AsNoTracking().Where(t => incluirInativos || t.Ativo).OrderBy(t => t.Nome).ToListAsync(ct);

    /// <inheritdoc />
    public Task<TipoAtendimento?> ObterAsync(Guid id, CancellationToken ct) => db.TiposAtendimento.FirstOrDefaultAsync(t => t.Id == id, ct);

    /// <inheritdoc />
    public void Adicionar(TipoAtendimento tipo) => db.TiposAtendimento.Add(tipo);

    /// <inheritdoc />
    public Task<bool> NomeEmUsoAsync(string nome, Guid? excetoId, CancellationToken ct) =>
        db.TiposAtendimento.AnyAsync(t => t.Nome == nome && t.Id != excetoId, ct);

    /// <inheritdoc />
    public void InformarVersao(TipoAtendimento tipo, uint versao) => db.Entry(tipo).Property(t => t.Versao).OriginalValue = versao;
}

/// <summary>Parâmetros da clínica lidos do banco com <see cref="IMemoryCache"/> e invalidados na alteração (DT-16).</summary>
public sealed class ParametrosServico(ClinicaDbContext db, IMemoryCache cache) : IParametros
{
    private const string ChaveCache = "parametros-clinica";

    /// <inheritdoc />
    public async Task<ParametrosClinica> ObterAsync(CancellationToken ct) =>
        await cache.GetOrCreateAsync(ChaveCache, async entrada =>
        {
            // shortcut: a expiração limita o dado velho se uma leitura repopular o cache antes do commit do PUT; subir para invalidação pós-commit se a janela incomodar.
            entrada.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            var valores = await db.Parametros.AsNoTracking().ToDictionaryAsync(p => p.Chave, p => p.Valor, ct);
            return Converter(valores);
        }) ?? throw new InvalidOperationException("Parâmetros não carregados.");

    /// <inheritdoc />
    public async Task AlterarAsync(ParametrosClinica valores, CancellationToken ct)
    {
        var atuais = await db.Parametros.ToDictionaryAsync(p => p.Chave, ct);
        atuais[Parametro.JanelaAgendaMeses].Alterar(valores.JanelaAgendaMeses.ToString(CultureInfo.InvariantCulture));
        atuais[Parametro.DescontoDinheiroPercentual].Alterar(valores.DescontoDinheiroPercentual.ToString(CultureInfo.InvariantCulture));
        atuais[Parametro.AntecedenciaCancelamentoHoras].Alterar(valores.AntecedenciaCancelamentoHoras.ToString(CultureInfo.InvariantCulture));
        cache.Remove(ChaveCache);
    }

    private static ParametrosClinica Converter(Dictionary<string, string> v) => new(
        int.Parse(v[Parametro.JanelaAgendaMeses], CultureInfo.InvariantCulture),
        decimal.Parse(v[Parametro.DescontoDinheiroPercentual], CultureInfo.InvariantCulture),
        int.Parse(v[Parametro.AntecedenciaCancelamentoHoras], CultureInfo.InvariantCulture));
}
