using Clinica.Application.Common;
using Clinica.Application.Relatorios;
using Clinica.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Infrastructure.Cadastros;

/// <summary>Agregações dos relatórios em SQL (<c>date_trunc</c> sobre o horário local), sem carregar linhas no processo.</summary>
public sealed class RelatoriosRepositorio(ClinicaDbContext db) : IRelatorios
{
    // Linhas das consultas; as colunas são nomeadas pelos aliases entre aspas.
    private sealed record LinhaValor(DateOnly Periodo, decimal Valor, long Quantidade);

    private sealed record LinhaAtendimento(DateOnly? Periodo, long Atendimentos, long Pacientes);

    /// <summary>Mapeamento fixo: o texto do usuário nunca chega ao SQL.</summary>
    private static string Unidade(AgrupamentoRelatorio a) => a switch { AgrupamentoRelatorio.Dia => "day", AgrupamentoRelatorio.Semana => "week", _ => "month" };

    /// <inheritdoc />
    public async Task<DadosRelatorio> DadosAsync(FiltroRelatorio f, CancellationToken ct)
    {
        var de = RelogioClinica.ParaUtc(f.De.ToDateTime(TimeOnly.MinValue));
        var ate = RelogioClinica.ParaUtc(f.Ate.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var unidade = Unidade(f.Agrupamento);
        var medico = f.MedicoId;
        var tipo = f.TipoAtendimentoId;

        var cobrado = await db.Database.SqlQuery<LinhaValor>($"""
            SELECT date_trunc({unidade}, registrada_em AT TIME ZONE 'America/Sao_Paulo')::date AS "Periodo",
                   sum(valor_final) AS "Valor", count(*) AS "Quantidade"
            FROM clinica.cobrancas
            WHERE registrada_em >= {de} AND registrada_em < {ate}
              AND ({medico}::uuid IS NULL OR medico_id = {medico}::uuid) AND ({tipo}::uuid IS NULL OR tipo_atendimento_id = {tipo}::uuid)
            GROUP BY 1
            """).ToListAsync(ct);

        var estornos = await db.Database.SqlQuery<LinhaValor>($"""
            SELECT date_trunc({unidade}, estornada_em AT TIME ZONE 'America/Sao_Paulo')::date AS "Periodo",
                   sum(valor_final) AS "Valor", count(*) AS "Quantidade"
            FROM clinica.cobrancas
            WHERE estornada AND estornada_em >= {de} AND estornada_em < {ate}
              AND ({medico}::uuid IS NULL OR medico_id = {medico}::uuid) AND ({tipo}::uuid IS NULL OR tipo_atendimento_id = {tipo}::uuid)
            GROUP BY 1
            """).ToListAsync(ct);

        // ROLLUP acrescenta a linha com Periodo nulo: pacientes distintos do intervalo inteiro, que não é a soma das linhas.
        var atendimentos = await db.Database.SqlQuery<LinhaAtendimento>($"""
            SELECT periodo AS "Periodo", count(*) AS "Atendimentos", count(DISTINCT paciente_id) AS "Pacientes"
            FROM (
                SELECT date_trunc({unidade}, inicio AT TIME ZONE 'America/Sao_Paulo')::date AS periodo, paciente_id
                FROM clinica.turnos
                WHERE status = 'Atendido' AND inicio >= {de} AND inicio < {ate}
                  AND ({medico}::uuid IS NULL OR medico_id = {medico}::uuid) AND ({tipo}::uuid IS NULL OR tipo_atendimento_id = {tipo}::uuid)
            ) t
            GROUP BY ROLLUP (periodo)
            """).ToListAsync(ct);

        return new(
            [.. cobrado.Select(l => new ValorPeriodo(l.Periodo, l.Valor, (int)l.Quantidade))],
            [.. estornos.Select(l => new ValorPeriodo(l.Periodo, l.Valor, (int)l.Quantidade))],
            [.. atendimentos.Select(l => new AtendimentoPeriodo(l.Periodo, (int)l.Atendimentos, (int)l.Pacientes))]);
    }
}
