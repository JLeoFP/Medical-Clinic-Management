using Clinica.Application.Pacientes;
using Clinica.Domain.Pacientes;
using Clinica.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Infrastructure.Cadastros;

/// <summary>Repositório de pacientes sobre o <see cref="ClinicaDbContext"/> do escopo.</summary>
public sealed class PacientesRepositorio(ClinicaDbContext db) : IPacientes
{
    /// <inheritdoc />
    public Task<Paciente?> ObterAsync(Guid id, CancellationToken ct) => db.Pacientes.FirstOrDefaultAsync(p => p.Id == id, ct);

    /// <inheritdoc />
    public void Adicionar(Paciente paciente) => db.Pacientes.Add(paciente);

    /// <inheritdoc />
    public Task<Paciente?> BuscarPorCpfAsync(string cpf, Guid? excetoId, CancellationToken ct) =>
        db.Pacientes.AsNoTracking().FirstOrDefaultAsync(p => p.Cpf == cpf && p.Id != excetoId, ct);

    /// <inheritdoc />
    public Task<bool> EmailEmUsoAsync(string email, Guid? excetoId, CancellationToken ct) =>
        db.Pacientes.AnyAsync(p => p.Email == email && p.Id != excetoId, ct);

    /// <inheritdoc />
    public Task<bool> UsuarioVinculadoAsync(Guid usuarioId, CancellationToken ct) =>
        db.Pacientes.AnyAsync(p => p.UsuarioId == usuarioId, ct);

    /// <inheritdoc />
    public Task<Paciente?> ObterPorUsuarioAsync(Guid usuarioId, CancellationToken ct) =>
        db.Pacientes.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);

    /// <inheritdoc />
    public async Task<(IReadOnlyList<Paciente> Itens, int Total)> BuscarAsync(string? termo, int pagina, int tamanho, CancellationToken ct)
    {
        var consulta = db.Pacientes.AsNoTracking();
        if (!string.IsNullOrEmpty(termo))
        {
            if (termo.All(c => char.IsAsciiDigit(c) || c is '.' or '-'))
            {
                var cpf = Cpf.SoDigitos(termo);
                consulta = consulta.Where(p => p.Cpf.StartsWith(cpf));
            }
            else
            {
                // shortcut: o índice composto só atende ao prefixo de nome; o OR por sobrenome varre a tabela. Criar índice próprio em lower(sobrenome) se a base crescer.
                var padrao = termo.ToLowerInvariant().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
                // ToLower() é traduzido pelo provedor para lower() do PostgreSQL (o analisador de cultura não se aplica ao SQL).
#pragma warning disable CA1304, CA1311
                consulta = consulta.Where(p => EF.Functions.Like(p.Nome.ToLower(), padrao, "\\") || EF.Functions.Like(p.Sobrenome.ToLower(), padrao, "\\"));
#pragma warning restore CA1304, CA1311
            }
        }

        var total = await consulta.CountAsync(ct);
        var itens = await consulta.OrderBy(p => p.Nome).ThenBy(p => p.Sobrenome).ThenBy(p => p.Id)
            .Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync(ct);
        return (itens, total);
    }

    /// <inheritdoc />
    public void InformarVersao(Paciente paciente, uint versao) => db.Entry(paciente).Property(p => p.Versao).OriginalValue = versao;
}
