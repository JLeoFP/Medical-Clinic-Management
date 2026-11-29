using Clinica.Application.Auth;
using MediatR;
using Microsoft.AspNetCore.Antiforgery;

namespace Clinica.Api.Endpoints;

/// <summary>Corpo do login (API-01).</summary>
/// <param name="Email">E-mail do usuário.</param>
/// <param name="Senha">Senha.</param>
public sealed record LoginRequisicao(string Email, string Senha);

/// <summary>Corpo de API-04.</summary>
/// <param name="Email">E-mail da conta.</param>
public sealed record EsqueciSenhaRequisicao(string Email);

/// <summary>Corpo de API-05.</summary>
/// <param name="UsuarioId">Conta do link (<c>u</c>).</param>
/// <param name="Token">Token do link.</param>
/// <param name="NovaSenha">Nova senha.</param>
public sealed record RedefinirSenhaRequisicao(Guid UsuarioId, string Token, string NovaSenha);

/// <summary>API-01 a API-05: login, restauração de sessão, logout e recuperação de senha.</summary>
public static class AuthEndpoints
{
    /// <summary>Mapeia <c>/auth</c> no grupo da API.</summary>
    public static RouteGroupBuilder MapAuth(this RouteGroupBuilder api)
    {
        var grupo = api.MapGroup("/auth").WithTags("Autenticação");

        grupo.MapPost("/login", async (LoginRequisicao corpo, ISender mediador, IAntiforgery af, HttpContext http, CancellationToken ct) =>
        {
            var usuario = await mediador.Send(new LoginCommand(corpo.Email, corpo.Senha), ct);
            // O token é vinculado ao usuário: reemite após a sessão ser criada (HttpContext.User já é o novo usuário).
            ValidacaoAntiforgeryFilter.EmitirToken(http, af);
            return Results.Ok(usuario);
        }).AllowAnonymous().RequireRateLimiting(ConfiguracaoApi.PoliticaLimiteAcesso);

        grupo.MapGet("/sessao", async (ISender mediador, IAntiforgery af, HttpContext http, CancellationToken ct) =>
        {
            var usuario = await mediador.Send(new ObterSessaoQuery(), ct);
            ValidacaoAntiforgeryFilter.EmitirToken(http, af);
            return usuario is null ? Results.NoContent() : Results.Ok(usuario);
        }).AllowAnonymous();

        grupo.MapPost("/esqueci-senha", async (EsqueciSenhaRequisicao corpo, ISender mediador, CancellationToken ct) =>
        {
            await mediador.Send(new SolicitarRecuperacaoSenhaCommand(corpo.Email), ct);
            return Results.Accepted(value: new SolicitacaoAceitaDto(MensagensRecuperacao.Solicitada));
        }).AllowAnonymous().RequireRateLimiting(ConfiguracaoApi.PoliticaLimiteAcesso);

        grupo.MapPost("/redefinir-senha", async (RedefinirSenhaRequisicao corpo, ISender mediador, CancellationToken ct) =>
        {
            await mediador.Send(new RedefinirSenhaCommand(corpo.UsuarioId, corpo.Token, corpo.NovaSenha), ct);
            return Results.NoContent();
        }).AllowAnonymous().RequireRateLimiting(ConfiguracaoApi.PoliticaLimiteAcesso);

        grupo.MapPost("/logout", async (ISender mediador, IAntiforgery af, HttpContext http, CancellationToken ct) =>
        {
            await mediador.Send(new LogoutCommand(), ct);
            // Após o logout, HttpContext.User ainda é o usuário anterior; gera token anônimo na próxima chamada a /sessao.
            http.Response.Cookies.Delete(ValidacaoAntiforgeryFilter.NomeCookieToken, new CookieOptions { Secure = true, Path = "/" });
            return Results.NoContent();
        }).RequireAuthorization();

        return api;
    }
}
