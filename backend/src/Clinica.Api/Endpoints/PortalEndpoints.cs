using System.Security.Claims;
using Clinica.Application.Portal;
using MediatR;

namespace Clinica.Api.Endpoints;

/// <summary>Corpo de API-06.</summary>
/// <param name="Email">E-mail da conta.</param>
/// <param name="Senha">Senha da conta.</param>
public sealed record CriarContaRequisicao(string Email, string Senha);

/// <summary>Corpo de API-47.</summary>
/// <param name="UsuarioId">Conta do link (<c>u</c>).</param>
/// <param name="Token">Token do link.</param>
public sealed record ConfirmarEmailRequisicao(Guid UsuarioId, string Token);

/// <summary>Resposta 202 de API-06.</summary>
/// <param name="Mensagem">Mensagem igual para qualquer e-mail (RN-13).</param>
public sealed record SolicitacaoAceitaDto(string Mensagem);

/// <summary>API-06, API-47 e API-48: conta e cadastro do paciente no portal.</summary>
public static class PortalEndpoints
{
    /// <summary>Mapeia <c>/portal</c> no grupo da API.</summary>
    public static RouteGroupBuilder MapPortal(this RouteGroupBuilder api)
    {
        var grupo = api.MapGroup("/portal").WithTags("Portal");

        grupo.MapPost("/cadastro", async (CriarContaRequisicao corpo, ISender mediador, CancellationToken ct) =>
        {
            await mediador.Send(new CriarContaPortalCommand(corpo.Email, corpo.Senha), ct);
            return Results.Accepted(value: new SolicitacaoAceitaDto(MensagensPortal.CadastroSolicitado));
        }).AllowAnonymous().RequireRateLimiting(ConfiguracaoApi.PoliticaLimiteAcesso);

        grupo.MapPost("/cadastro/confirmar", async (ConfirmarEmailRequisicao corpo, ISender mediador, CancellationToken ct) =>
            Results.Ok(await mediador.Send(new ConfirmarEmailPortalCommand(corpo.UsuarioId, corpo.Token), ct)))
            .AllowAnonymous().RequireRateLimiting(ConfiguracaoApi.PoliticaLimiteAcesso);

        grupo.MapPost("/meu-cadastro", async (CompletarCadastroPortalCommand corpo, ClaimsPrincipal usuario, ISender mediador, CancellationToken ct) =>
        {
            // Conta e e-mail vêm da sessão: o corpo nunca decide a quem o cadastro pertence (RN-14, RN-17).
            if (!Guid.TryParse(usuario.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId) || usuario.FindFirstValue(ClaimTypes.Email) is not { } email)
            {
                return Results.Unauthorized();
            }

            var criado = await mediador.Send(corpo with { UsuarioId = usuarioId, Email = email }, ct);
            return Results.Created("/api/v1/portal/meu-cadastro", criado);
        }).RequireAuthorization(ConfiguracaoApi.Policies.Paciente);

        return api;
    }
}
