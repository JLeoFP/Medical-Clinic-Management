using Clinica.Application.Pacientes;
using MediatR;

namespace Clinica.Api.Endpoints;

/// <summary>API-11 a API-14: busca, cadastro, ficha e edição de pacientes (incremento 1b).</summary>
public static class PacientesEndpoints
{
    /// <summary>Mapeia <c>/pacientes</c> no grupo da API.</summary>
    public static RouteGroupBuilder MapPacientes(this RouteGroupBuilder api)
    {
        var grupo = api.MapGroup("/pacientes").WithTags("Pacientes");

        grupo.MapGet("", (ISender m, string? busca, int? page, int? pageSize, CancellationToken ct) =>
            m.Send(new BuscarPacientesQuery(busca, page ?? 1, pageSize ?? 20), ct)).RequireAuthorization(ConfiguracaoApi.Policies.Interno);

        grupo.MapGet("/{id:guid}", (Guid id, ISender m, CancellationToken ct) => m.Send(new ObterFichaPacienteQuery(id), ct))
            .RequireAuthorization(ConfiguracaoApi.Policies.Interno);

        grupo.MapPost("", async (CadastrarPacienteCommand c, ISender m, CancellationToken ct) =>
        {
            var criado = await m.Send(c, ct);
            return Results.Created($"/api/v1/pacientes/{criado.Id}", criado);
        }).RequireAuthorization(ConfiguracaoApi.Policies.AdministradorOuRecepcao);

        grupo.MapPut("/{id:guid}", (Guid id, EditarPacienteCommand c, ISender m, CancellationToken ct) =>
            m.Send(c with { Id = id }, ct)).RequireAuthorization(ConfiguracaoApi.Policies.AdministradorOuRecepcao);

        return api;
    }
}
