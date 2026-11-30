using Clinica.Application.Controles;
using MediatR;

namespace Clinica.Api.Endpoints;

/// <summary>API-18 a API-21: lista de trabalho, consulta geral, tentativas de contato e cancelamento de controles (incremento 1d-ii).</summary>
public static class ControlesEndpoints
{
    /// <summary>Mapeia <c>/controles</c> no grupo da API.</summary>
    public static RouteGroupBuilder MapControles(this RouteGroupBuilder api)
    {
        var grupo = api.MapGroup("/controles").WithTags("Controles");

        grupo.MapGet("/lista-trabalho", (ISender m, CancellationToken ct) => m.Send(new ListaTrabalhoQuery(), ct))
            .RequireAuthorization(ConfiguracaoApi.Policies.AdministradorOuRecepcao);

        grupo.MapGet("/indicadores", (ISender m, CancellationToken ct) => m.Send(new IndicadoresControlesQuery(), ct))
            .RequireAuthorization(ConfiguracaoApi.Policies.AdministradorOuRecepcao);

        grupo.MapGet("", (ISender m, Guid? medicoId, string? status, DateOnly? de, DateOnly? ate, int? page, int? pageSize, CancellationToken ct) =>
            m.Send(new ListarControlesQuery(medicoId, status, de, ate, page ?? 1, pageSize ?? 20), ct))
            .RequireAuthorization(ConfiguracaoApi.Policies.Interno);

        grupo.MapGet("/{id:guid}/tentativas-contato", (Guid id, ISender m, CancellationToken ct) => m.Send(new ListarTentativasQuery(id), ct))
            .RequireAuthorization(ConfiguracaoApi.Policies.AdministradorOuRecepcao);

        grupo.MapPost("/{id:guid}/tentativas-contato", async (Guid id, RegistrarTentativaContatoCommand c, ISender m, CancellationToken ct) =>
            Results.Created($"/api/v1/controles/{id}/tentativas-contato", await m.Send(c with { ControleId = id }, ct)))
            .RequireAuthorization(ConfiguracaoApi.Policies.AdministradorOuRecepcao);

        grupo.MapPost("/{id:guid}/cancelar", (Guid id, CancelarControleCommand c, ISender m, CancellationToken ct) =>
            m.Send(c with { Id = id }, ct)).RequireAuthorization(ConfiguracaoApi.Policies.Interno);

        return api;
    }
}
