using Clinica.Application.Relatorios;
using MediatR;

namespace Clinica.Api.Endpoints;

/// <summary>API-43 e API-44: relatório de faturamento e atendimentos e sua exportação (incremento 3b); só Administrador.</summary>
public static class RelatoriosEndpoints
{
    /// <summary>Mapeia <c>/relatorios</c> no grupo da API.</summary>
    public static RouteGroupBuilder MapRelatorios(this RouteGroupBuilder api)
    {
        var grupo = api.MapGroup("/relatorios").WithTags("Relatórios").RequireAuthorization(ConfiguracaoApi.Policies.Administrador);

        grupo.MapGet("/faturamento", (DateOnly? de, DateOnly? ate, string? agrupamento, Guid? medicoId, Guid? tipoAtendimentoId, ISender m, CancellationToken ct) =>
            m.Send(new ObterFaturamentoQuery(de, ate, agrupamento, medicoId, tipoAtendimentoId), ct));

        grupo.MapGet("/faturamento/exportar", async (
            DateOnly? de, DateOnly? ate, string? agrupamento, Guid? medicoId, Guid? tipoAtendimentoId, string? formato, ISender m, CancellationToken ct) =>
        {
            var a = await m.Send(new ExportarFaturamentoQuery(de, ate, agrupamento, medicoId, tipoAtendimentoId, formato), ct);
            return Results.File(a.Conteudo, a.TipoMidia, a.Nome);
        });

        return api;
    }
}
