using Clinica.Infrastructure.Jobs;

namespace Clinica.Api.Endpoints;

/// <summary>Relógio do sistema que pode ser deslocado em tempo de execução; registrado somente em <c>Development</c> (TDD §17).</summary>
public sealed class RelogioDeslocavel : TimeProvider
{
    private long _deslocamentoTicks;

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + TimeSpan.FromTicks(Interlocked.Read(ref _deslocamentoTicks));

    /// <summary>Faz o relógio marcar <paramref name="alvo"/> agora (e seguir andando a partir dele).</summary>
    public void DefinirPara(DateTimeOffset alvo) => Interlocked.Exchange(ref _deslocamentoTicks, (alvo - base.GetUtcNow()).Ticks);

    /// <summary>Adianta o relógio.</summary>
    public void Avancar(TimeSpan intervalo) => Interlocked.Add(ref _deslocamentoTicks, intervalo.Ticks);
}

/// <summary>Corpo do avanço de relógio: informe <c>definirPara</c> (instante) ou <c>avancarDias</c>.</summary>
/// <param name="DefinirPara">Instante a ser marcado pelo relógio.</param>
/// <param name="AvancarDias">Dias a adiantar.</param>
public sealed record AvancoDeRelogio(DateTimeOffset? DefinirPara, int? AvancarDias);

/// <summary>Endpoint de apoio ao E2E: desloca o relógio e executa o ciclo diário dos jobs (equivale a esperar o tick das 00:05). Só em <c>Development</c>.</summary>
public static class DevEndpoints
{
    /// <summary>Mapeia <c>POST /dev/relogio</c>; chamar apenas quando o ambiente for <c>Development</c>.</summary>
    public static RouteGroupBuilder MapDev(this RouteGroupBuilder api)
    {
        api.MapPost("/dev/relogio", async (AvancoDeRelogio corpo, RelogioDeslocavel relogio, JobsEmSegundoPlano jobs, CancellationToken ct) =>
        {
            if (corpo.DefinirPara is { } alvo)
            {
                relogio.DefinirPara(alvo);
            }
            else if (corpo.AvancarDias is { } dias)
            {
                relogio.Avancar(TimeSpan.FromDays(dias));
            }
            else
            {
                return Results.BadRequest(new { erro = "Informe definirPara ou avancarDias." });
            }

            await jobs.ExecutarCicloAsync(ct);
            return Results.Ok(new { agora = relogio.GetUtcNow() });
        }).AllowAnonymous().WithTags("Desenvolvimento");

        return api;
    }
}
