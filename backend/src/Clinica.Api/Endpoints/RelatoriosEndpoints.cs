using Clinica.Application.Relatorios;
using MediatR;

namespace Clinica.Api.Endpoints;

/// <summary>API-43: relatório de faturamento e atendimentos (incremento 3b); só Administrador.</summary>
public static class RelatoriosEndpoints
{
    /// <summary>Mapeia <c>/relatorios</c> no grupo da API.</summary>
    public static RouteGroupBuilder MapRelatorios(this RouteGroupBuilder api)
    {
        var grupo = api.MapGroup("/relatorios").WithTags("Relatórios").RequireAuthorization(ConfiguracaoApi.Policies.Administrador);

        grupo.MapGet("/faturamento", (DateOnly? de, DateOnly? ate, string? agrupamento, Guid? medicoId, Guid? tipoAtendimentoId, ISender m, CancellationToken ct) =>
            m.Send(new ObterFaturamentoQuery(de, ate, agrupamento, medicoId, tipoAtendimentoId), ct));

        return api;
    }
}
