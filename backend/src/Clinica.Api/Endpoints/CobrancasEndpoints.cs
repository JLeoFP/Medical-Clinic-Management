using Clinica.Application.Cobrancas;
using MediatR;

namespace Clinica.Api.Endpoints;

/// <summary>API-38 a API-42 e API-50: cobranças, estorno e fechamento de caixa (incremento 3a).</summary>
public static class CobrancasEndpoints
{
    /// <summary>Mapeia <c>/cobrancas</c> e <c>/caixa/fechamentos</c> no grupo da API; só Administrador e Recepção.</summary>
    public static RouteGroupBuilder MapCobrancas(this RouteGroupBuilder api)
    {
        var cobrancas = api.MapGroup("/cobrancas").WithTags("Cobranças").RequireAuthorization(ConfiguracaoApi.Policies.AdministradorOuRecepcao);

        cobrancas.MapGet("/previa", (Guid turnoId, string? meioPagamento, ISender m, CancellationToken ct) =>
            m.Send(new PreviaCobrancaQuery(turnoId, meioPagamento), ct));

        cobrancas.MapGet("", (DateOnly? data, DateOnly? turnosDaData, ISender m, CancellationToken ct) =>
            m.Send(new ListarCobrancasQuery(data, turnosDaData), ct));

        cobrancas.MapPost("", async (RegistrarCobrancaCommand c, ISender m, CancellationToken ct) =>
        {
            var criada = await m.Send(c, ct);
            return Results.Created($"/api/v1/cobrancas/{criada.Id}", criada);
        });

        cobrancas.MapPost("/{id:guid}/estornar", (Guid id, EstornarCobrancaCommand c, ISender m, CancellationToken ct) =>
            m.Send(c with { Id = id }, ct));

        var caixa = api.MapGroup("/caixa/fechamentos").WithTags("Caixa").RequireAuthorization(ConfiguracaoApi.Policies.AdministradorOuRecepcao);

        caixa.MapPost("", async (FecharCaixaCommand c, ISender m, CancellationToken ct) =>
        {
            var f = await m.Send(c, ct);
            return Results.Created($"/api/v1/caixa/fechamentos/{f.Data:yyyy-MM-dd}", f);
        });

        caixa.MapGet("/{data}", (DateOnly data, ISender m, CancellationToken ct) => m.Send(new ObterFechamentoQuery(data), ct));

        return api;
    }
}
