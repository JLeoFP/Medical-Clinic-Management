using Clinica.Application.Prontuario;
using MediatR;

namespace Clinica.Api.Endpoints;

/// <summary>API-15 a API-17: história clínica, registro e correção de evoluções (incremento 1d-i); exclusivo do Médico. Não há rota de exclusão (DT-15).</summary>
public static class ProntuarioEndpoints
{
    /// <summary>Mapeia <c>/pacientes/{id}/evolucoes</c> e <c>/evolucoes/{id}</c> no grupo da API.</summary>
    public static RouteGroupBuilder MapProntuario(this RouteGroupBuilder api)
    {
        api.MapGet("/pacientes/{id:guid}/evolucoes", (Guid id, ISender m, CancellationToken ct) => m.Send(new ListarEvolucoesQuery(id), ct))
            .RequireAuthorization(ConfiguracaoApi.Policies.ConteudoClinico).WithTags("Prontuário");

        api.MapPost("/pacientes/{id:guid}/evolucoes", async (Guid id, RegistrarEvolucaoCommand c, ISender m, CancellationToken ct) =>
        {
            var criada = await m.Send(c with { PacienteId = id }, ct);
            return Results.Created($"/api/v1/pacientes/{id}/evolucoes", criada);
        }).RequireAuthorization(ConfiguracaoApi.Policies.ConteudoClinico).WithTags("Prontuário");

        api.MapPut("/evolucoes/{id:guid}", (Guid id, CorrigirEvolucaoCommand c, ISender m, CancellationToken ct) =>
            m.Send(c with { Id = id }, ct)).RequireAuthorization(ConfiguracaoApi.Policies.ConteudoClinico).WithTags("Prontuário");

        return api;
    }
}
