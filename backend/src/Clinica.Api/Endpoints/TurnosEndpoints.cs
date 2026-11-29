using Clinica.Application.Agenda;
using MediatR;

namespace Clinica.Api.Endpoints;

/// <summary>API-28 a API-32: horários livres, consulta, marcação, reprogramação e cancelamento de turnos (incremento 1c).</summary>
public static class TurnosEndpoints
{
    /// <summary>Mapeia <c>/medicos/{id}/horarios-livres</c> e <c>/turnos</c> no grupo da API.</summary>
    public static RouteGroupBuilder MapTurnos(this RouteGroupBuilder api)
    {
        api.MapGet("/medicos/{id:guid}/horarios-livres", (Guid id, DateOnly data, ISender m, CancellationToken ct) =>
            m.Send(new ObterHorariosLivresQuery(id, data), ct)).RequireAuthorization(ConfiguracaoApi.Policies.HorariosLivres);

        var grupo = api.MapGroup("/turnos").WithTags("Turnos");

        // `data` consulta um dia; `de`/`ate` consultam um intervalo (visão semanal).
        grupo.MapGet("", (ISender m, DateOnly? data, DateOnly? de, DateOnly? ate, Guid? medicoId, CancellationToken ct) =>
            m.Send(new ListarTurnosQuery(data ?? de ?? DateOnly.MinValue, data ?? ate ?? de ?? DateOnly.MinValue, medicoId), ct))
            .RequireAuthorization(ConfiguracaoApi.Policies.Interno);

        grupo.MapPost("", async (MarcarTurnoCommand c, ISender m, CancellationToken ct) =>
        {
            var criado = await m.Send(c, ct);
            return Results.Created($"/api/v1/turnos/{criado.Id}", criado);
        }).RequireAuthorization(ConfiguracaoApi.Policies.AdministradorOuRecepcao);

        grupo.MapPut("/{id:guid}/reprogramar", (Guid id, ReprogramarTurnoCommand c, ISender m, CancellationToken ct) =>
            m.Send(c with { Id = id }, ct)).RequireAuthorization(ConfiguracaoApi.Policies.AdministradorOuRecepcao);

        grupo.MapPost("/{id:guid}/cancelar", (Guid id, CancelarTurnoCommand c, ISender m, CancellationToken ct) =>
            m.Send(c with { Id = id }, ct)).RequireAuthorization(ConfiguracaoApi.Policies.AdministradorOuRecepcao);

        return api;
    }
}
