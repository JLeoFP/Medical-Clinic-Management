using Clinica.Application.Common;
using FluentValidation;
using MediatR;

namespace Clinica.Application.Relatorios;

/// <summary>Unidade de agrupamento do relatório (API-43).</summary>
public enum AgrupamentoRelatorio
{
    /// <summary>Um período por dia.</summary>
    Dia,

    /// <summary>Um período por semana, iniciando na segunda-feira.</summary>
    Semana,

    /// <summary>Um período por mês.</summary>
    Mes,
}

/// <summary>Linha do relatório de faturamento e atendimentos (API-43).</summary>
/// <param name="Periodo">Data inicial do período (dia, segunda-feira ou dia 1).</param>
/// <param name="Cobrado">Valor final das cobranças registradas no período, inclusive as estornadas depois.</param>
/// <param name="Estornos">Valor final das cobranças estornadas no período, de qualquer dia de registro.</param>
/// <param name="Faturamento"><paramref name="Cobrado"/> menos <paramref name="Estornos"/> (pode ser negativo).</param>
/// <param name="QuantidadeCobrancas">Cobranças registradas no período.</param>
/// <param name="Atendimentos">Turnos atendidos no período.</param>
/// <param name="PacientesAtendidos">Pacientes distintos dos turnos atendidos no período.</param>
public sealed record LinhaRelatorioDto(
    DateOnly Periodo, decimal Cobrado, decimal Estornos, decimal Faturamento, int QuantidadeCobrancas, int Atendimentos, int PacientesAtendidos);

/// <summary>Totais do intervalo inteiro; os pacientes são distintos no intervalo, não a soma das linhas.</summary>
/// <param name="Cobrado">Soma do cobrado.</param>
/// <param name="Estornos">Soma dos estornos.</param>
/// <param name="Faturamento">Cobrado menos estornos.</param>
/// <param name="QuantidadeCobrancas">Soma das cobranças.</param>
/// <param name="Atendimentos">Soma dos atendimentos.</param>
/// <param name="PacientesAtendidos">Pacientes distintos no intervalo.</param>
public sealed record TotaisRelatorioDto(decimal Cobrado, decimal Estornos, decimal Faturamento, int QuantidadeCobrancas, int Atendimentos, int PacientesAtendidos);

/// <summary>Resposta de API-43 e fonte única da exportação (API-44).</summary>
/// <param name="De">Início do intervalo (inclusive).</param>
/// <param name="Ate">Fim do intervalo (inclusive).</param>
/// <param name="Agrupamento">dia, semana ou mes.</param>
/// <param name="Linhas">Uma linha por período, em ordem cronológica.</param>
/// <param name="Totais">Totais do intervalo.</param>
public sealed record RelatorioFaturamentoDto(
    DateOnly De, DateOnly Ate, string Agrupamento, IReadOnlyList<LinhaRelatorioDto> Linhas, TotaisRelatorioDto Totais);

/// <summary>Filtro das consultas do relatório; o intervalo é de datas locais.</summary>
/// <param name="De">Início (inclusive).</param>
/// <param name="Ate">Fim (inclusive).</param>
/// <param name="Agrupamento">Unidade dos períodos.</param>
/// <param name="MedicoId">Médico opcional.</param>
/// <param name="TipoAtendimentoId">Tipo de atendimento opcional.</param>
public sealed record FiltroRelatorio(DateOnly De, DateOnly Ate, AgrupamentoRelatorio Agrupamento, Guid? MedicoId, Guid? TipoAtendimentoId);

/// <summary>Valor e quantidade de cobranças de um período (esparso: períodos sem movimento não vêm).</summary>
/// <param name="Periodo">Data inicial do período.</param>
/// <param name="Valor">Soma do valor final.</param>
/// <param name="Quantidade">Cobranças no período.</param>
public sealed record ValorPeriodo(DateOnly Periodo, decimal Valor, int Quantidade);

/// <summary>Turnos atendidos de um período; <c>Periodo</c> nulo é o total do intervalo (ROLLUP).</summary>
/// <param name="Periodo">Data inicial do período, ou nulo no total.</param>
/// <param name="Atendimentos">Turnos atendidos.</param>
/// <param name="Pacientes">Pacientes distintos.</param>
public sealed record AtendimentoPeriodo(DateOnly? Periodo, int Atendimentos, int Pacientes);

/// <summary>Resultado bruto das três consultas agregadas.</summary>
/// <param name="Cobrado">Cobranças por <c>registrada_em</c>.</param>
/// <param name="Estornos">Cobranças estornadas por <c>estornada_em</c>.</param>
/// <param name="Atendimentos">Turnos atendidos por <c>inicio</c>, mais a linha de total.</param>
public sealed record DadosRelatorio(IReadOnlyList<ValorPeriodo> Cobrado, IReadOnlyList<ValorPeriodo> Estornos, IReadOnlyList<AtendimentoPeriodo> Atendimentos);

/// <summary>Leitura agregada para os relatórios (somente leitura).</summary>
public interface IRelatorios
{
    /// <summary>Agrega no banco, por período local, cobranças, estornos e atendimentos do intervalo e filtros.</summary>
    Task<DadosRelatorio> DadosAsync(FiltroRelatorio filtro, CancellationToken ct);
}

/// <summary>Monta as linhas do relatório a partir dos dados esparsos (D2).</summary>
public static class PeriodosRelatorio
{
    /// <summary>Texto da API para o agrupamento.</summary>
    public static string Texto(AgrupamentoRelatorio a) => a switch { AgrupamentoRelatorio.Dia => "dia", AgrupamentoRelatorio.Semana => "semana", _ => "mes" };

    /// <summary>Interpreta <c>dia</c>, <c>semana</c> ou <c>mes</c>; outro texto não é válido.</summary>
    public static bool TentarInterpretar(string? texto, out AgrupamentoRelatorio agrupamento)
    {
        agrupamento = default;
        var achado = Enum.GetValues<AgrupamentoRelatorio>().Where(a => string.Equals(Texto(a), texto, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (achado.Length == 1)
        {
            agrupamento = achado[0];
        }

        return achado.Length == 1;
    }

    /// <summary>Primeiro dia do período que contém a data.</summary>
    public static DateOnly Inicio(DateOnly data, AgrupamentoRelatorio a) => a switch
    {
        AgrupamentoRelatorio.Dia => data,
        AgrupamentoRelatorio.Semana => data.AddDays(-(((int)data.DayOfWeek + 6) % 7)),
        _ => new DateOnly(data.Year, data.Month, 1),
    };

    private static DateOnly Proximo(DateOnly inicio, AgrupamentoRelatorio a) => a switch
    {
        AgrupamentoRelatorio.Dia => inicio.AddDays(1),
        AgrupamentoRelatorio.Semana => inicio.AddDays(7),
        _ => inicio.AddMonths(1),
    };

    /// <summary>Uma linha por período de <paramref name="de"/> a <paramref name="ate"/>, com zeros onde não há movimento, e os totais.</summary>
    public static RelatorioFaturamentoDto Montar(DateOnly de, DateOnly ate, AgrupamentoRelatorio agrupamento, DadosRelatorio dados)
    {
        var cobrado = dados.Cobrado.ToDictionary(x => x.Periodo);
        var estornos = dados.Estornos.ToDictionary(x => x.Periodo);
        var atendimentos = dados.Atendimentos.Where(x => x.Periodo is not null).ToDictionary(x => x.Periodo!.Value);
        var linhas = new List<LinhaRelatorioDto>();
        for (var p = Inicio(de, agrupamento); p <= ate; p = Proximo(p, agrupamento))
        {
            var c = cobrado.GetValueOrDefault(p);
            var e = estornos.GetValueOrDefault(p)?.Valor ?? 0m;
            var a = atendimentos.GetValueOrDefault(p);
            linhas.Add(new(p, c?.Valor ?? 0m, e, (c?.Valor ?? 0m) - e, c?.Quantidade ?? 0, a?.Atendimentos ?? 0, a?.Pacientes ?? 0));
        }

        var totalCobrado = linhas.Sum(l => l.Cobrado);
        var totalEstornos = linhas.Sum(l => l.Estornos);
        var pacientes = dados.Atendimentos.FirstOrDefault(x => x.Periodo is null)?.Pacientes ?? 0;
        var totais = new TotaisRelatorioDto(
            totalCobrado, totalEstornos, totalCobrado - totalEstornos, linhas.Sum(l => l.QuantidadeCobrancas), linhas.Sum(l => l.Atendimentos), pacientes);
        return new(de, ate, Texto(agrupamento), linhas, totais);
    }
}

/// <summary>Regras de entrada compartilhadas pelo relatório e pela exportação (D3).</summary>
public static class RegrasRelatorio
{
    /// <summary>Maior intervalo aceito, em dias entre <c>de</c> e <c>ate</c>.</summary>
    public const int MaximoDias = 366;

    /// <summary>Valida <c>de</c>, <c>ate</c> e <c>agrupamento</c>.</summary>
    public static void Aplicar<T>(AbstractValidator<T> v, Func<T, DateOnly?> de, Func<T, DateOnly?> ate, Func<T, string?> agrupamento)
    {
        v.RuleFor(x => de(x)).NotNull().WithMessage("Informe a data inicial.").OverridePropertyName("de");
        v.RuleFor(x => ate(x)).NotNull().WithMessage("Informe a data final.").OverridePropertyName("ate");
        v.RuleFor(x => ate(x)).Must((x, a) => a is null || de(x) is null || a >= de(x))
            .WithMessage("A data final não pode ser anterior à inicial.").OverridePropertyName("ate");
        v.RuleFor(x => ate(x)).Must((x, a) => a is null || de(x) is null || a.Value.DayNumber - de(x)!.Value.DayNumber <= MaximoDias)
            .WithMessage($"O intervalo não pode passar de {MaximoDias} dias.").OverridePropertyName("ate");
        v.RuleFor(x => agrupamento(x)).Must(a => PeriodosRelatorio.TentarInterpretar(a, out _))
            .WithMessage("Agrupamento inválido (dia, semana ou mes).").OverridePropertyName("agrupamento");
    }

    /// <summary>Monta o filtro a partir de uma entrada já validada.</summary>
    public static FiltroRelatorio Filtro(DateOnly? de, DateOnly? ate, string? agrupamento, Guid? medicoId, Guid? tipoId)
    {
        _ = PeriodosRelatorio.TentarInterpretar(agrupamento, out var a);
        return new(de!.Value, ate!.Value, a, medicoId, tipoId);
    }
}

/// <summary>API-43: faturamento e atendimentos por período.</summary>
/// <param name="De">Início do intervalo (inclusive).</param>
/// <param name="Ate">Fim do intervalo (inclusive).</param>
/// <param name="Agrupamento">dia, semana ou mes.</param>
/// <param name="MedicoId">Filtro por médico.</param>
/// <param name="TipoAtendimentoId">Filtro por tipo de atendimento.</param>
public sealed record ObterFaturamentoQuery(DateOnly? De, DateOnly? Ate, string? Agrupamento, Guid? MedicoId, Guid? TipoAtendimentoId)
    : IQuery<RelatorioFaturamentoDto>;

/// <summary>Valida o período e o agrupamento.</summary>
public sealed class ObterFaturamentoValidator : AbstractValidator<ObterFaturamentoQuery>
{
    /// <summary>Cria o validador.</summary>
    public ObterFaturamentoValidator() => RegrasRelatorio.Aplicar(this, x => x.De, x => x.Ate, x => x.Agrupamento);
}

/// <summary>Consulta os dados agregados e monta as linhas.</summary>
public sealed class ObterFaturamentoHandler(IRelatorios relatorios) : IRequestHandler<ObterFaturamentoQuery, RelatorioFaturamentoDto>
{
    /// <inheritdoc />
    public async Task<RelatorioFaturamentoDto> Handle(ObterFaturamentoQuery r, CancellationToken ct)
    {
        var f = RegrasRelatorio.Filtro(r.De, r.Ate, r.Agrupamento, r.MedicoId, r.TipoAtendimentoId);
        return PeriodosRelatorio.Montar(f.De, f.Ate, f.Agrupamento, await relatorios.DadosAsync(f, ct));
    }
}

/// <summary>Gera os arquivos de exportação a partir do mesmo DTO exibido na tela (D4, DT-29).</summary>
public interface IExportadorFaturamento
{
    /// <summary>CSV em UTF-8 com BOM, separador <c>;</c> e decimais com vírgula.</summary>
    byte[] Csv(RelatorioFaturamentoDto relatorio);

    /// <summary>Planilha <c>.xlsx</c> com valores numéricos e datas.</summary>
    byte[] Xlsx(RelatorioFaturamentoDto relatorio);
}

/// <summary>Arquivo pronto para download.</summary>
/// <param name="Conteudo">Bytes do arquivo.</param>
/// <param name="TipoMidia">Tipo de mídia da resposta.</param>
/// <param name="Nome">Nome sugerido ao navegador.</param>
public sealed record ArquivoExportado(byte[] Conteudo, string TipoMidia, string Nome);

/// <summary>API-44: exporta o relatório de faturamento; mesmos parâmetros de API-43 mais <c>formato</c>.</summary>
/// <param name="De">Início do intervalo (inclusive).</param>
/// <param name="Ate">Fim do intervalo (inclusive).</param>
/// <param name="Agrupamento">dia, semana ou mes.</param>
/// <param name="MedicoId">Filtro por médico.</param>
/// <param name="TipoAtendimentoId">Filtro por tipo de atendimento.</param>
/// <param name="Formato">csv ou xlsx.</param>
public sealed record ExportarFaturamentoQuery(DateOnly? De, DateOnly? Ate, string? Agrupamento, Guid? MedicoId, Guid? TipoAtendimentoId, string? Formato)
    : IQuery<ArquivoExportado>;

/// <summary>Valida o período, o agrupamento e o formato.</summary>
public sealed class ExportarFaturamentoValidator : AbstractValidator<ExportarFaturamentoQuery>
{
    /// <summary>Cria o validador.</summary>
    public ExportarFaturamentoValidator()
    {
        RegrasRelatorio.Aplicar(this, x => x.De, x => x.Ate, x => x.Agrupamento);
        RuleFor(x => x.Formato).Must(f => f is "csv" or "xlsx").WithMessage("Formato inválido (csv ou xlsx).");
    }
}

/// <summary>Monta o relatório pela mesma consulta de API-43 e o converte no formato pedido.</summary>
public sealed class ExportarFaturamentoHandler(IRelatorios relatorios, IExportadorFaturamento exportador) : IRequestHandler<ExportarFaturamentoQuery, ArquivoExportado>
{
    /// <inheritdoc />
    public async Task<ArquivoExportado> Handle(ExportarFaturamentoQuery r, CancellationToken ct)
    {
        var f = RegrasRelatorio.Filtro(r.De, r.Ate, r.Agrupamento, r.MedicoId, r.TipoAtendimentoId);
        var dto = PeriodosRelatorio.Montar(f.De, f.Ate, f.Agrupamento, await relatorios.DadosAsync(f, ct));
        var nome = $"faturamento-{f.De:yyyy-MM-dd}-{f.Ate:yyyy-MM-dd}";
        return r.Formato == "csv"
            ? new(exportador.Csv(dto), "text/csv; charset=utf-8", $"{nome}.csv")
            : new(exportador.Xlsx(dto), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{nome}.xlsx");
    }
}
