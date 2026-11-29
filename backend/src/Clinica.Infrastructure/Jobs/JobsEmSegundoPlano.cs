using System.Text.Json;
using Clinica.Application.Cadastros;
using Clinica.Application.Common;
using Clinica.Domain.Auditoria;
using Clinica.Domain.Controles;
using Clinica.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Clinica.Infrastructure.Jobs;

/// <summary>
/// <c>BackgroundService</c> único (DT-23): executa JOB-01 (controles) e JOB-02 (sessões) na inicialização e diariamente às 00:05
/// (<c>America/Sao_Paulo</c>); se o JOB-01 falha, registra <c>Error</c> e tenta de novo na hora seguinte, sem derrubar a API.
/// </summary>
public sealed partial class JobsEmSegundoPlano(IServiceScopeFactory escopos, TimeProvider relogio, ILogger<JobsEmSegundoPlano> log)
    : BackgroundService
{
    /// <summary>Retenção de sessões expiradas ou revogadas.</summary>
    public static readonly TimeSpan RetencaoSessoes = TimeSpan.FromDays(30);

    /// <summary>Intervalo de nova tentativa depois de uma falha do JOB-01.</summary>
    public static readonly TimeSpan IntervaloNovaTentativa = TimeSpan.FromHours(1);

    private static readonly TimeSpan HorarioDiario = TimeSpan.FromMinutes(5);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(await ExecutarCicloAsync(stoppingToken), relogio, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Encerramento da aplicação.
        }
    }

    /// <summary>Executa os jobs uma vez e devolve quanto esperar até a próxima execução (1 h após falha; senão, até as 00:05 seguintes).</summary>
    public async Task<TimeSpan> ExecutarCicloAsync(CancellationToken ct)
    {
        var falhou = false;
        foreach (var job in new Func<CancellationToken, Task>[] { c => LimparSessoesAsync(c), c => AtualizarControlesAsync(c) })
        {
            try
            {
                await job(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                FalhaJob(log, ex);
                falhou = true;
            }
        }

        return falhou ? IntervaloNovaTentativa : AteProximaExecucaoDiaria(relogio.GetUtcNow());
    }

    /// <summary>Tempo até as próximas 00:05 no fuso da clínica.</summary>
    internal static TimeSpan AteProximaExecucaoDiaria(DateTimeOffset agoraUtc)
    {
        var local = RelogioClinica.ParaLocal(agoraUtc).DateTime;
        var proxima = local.Date + HorarioDiario;
        return RelogioClinica.ParaUtc(proxima <= local ? proxima.AddDays(1) : proxima) - agoraUtc;
    }

    /// <summary>JOB-02: remove sessões expiradas ou revogadas há mais de 30 dias; idempotente.</summary>
    /// <returns>Quantidade de linhas removidas.</returns>
    public async Task<int> LimparSessoesAsync(CancellationToken ct)
    {
        var limite = relogio.GetUtcNow() - RetencaoSessoes;
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<ClinicaDbContext>();
        var removidas = await db.Sessoes
            .Where(s => s.ExpiraEm < limite || s.ExpiraAbsolutoEm < limite || s.RevogadaEm < limite)
            .ExecuteDeleteAsync(ct);
        SessoesRemovidas(log, removidas);
        return removidas;
    }

    /// <summary>
    /// JOB-01 (RF-10, RN-02): move para <c>NaJanela</c> os controles <c>Pendente</c> com data prevista até hoje mais a janela de agenda.
    /// O <c>UPDATE</c> é condicional, então repetir no mesmo dia não altera nada; só grava auditoria (agregada, sem usuário) quando moveu algum.
    /// </summary>
    /// <returns>Quantidade de controles movidos.</returns>
    public async Task<int> AtualizarControlesAsync(CancellationToken ct)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<ClinicaDbContext>();
        var janela = (await escopo.ServiceProvider.GetRequiredService<IParametros>().ObterAsync(ct)).JanelaAgendaMeses;
        var agora = relogio.GetUtcNow();
        var limite = DateOnly.FromDateTime(RelogioClinica.ParaLocal(agora).DateTime).AddMonths(janela);

        var movidos = await db.Controles
            .Where(c => c.Status == StatusControle.Pendente && c.DataPrevista <= limite)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, StatusControle.NaJanela), ct);
        if (movidos > 0)
        {
            db.Auditoria.Add(new RegistroAuditoria(
                agora, AcaoAuditoria.Alteracao, "controles_futuros", dadosDepois: JsonSerializer.Serialize(new { job = "JOB-01", movidos })));
            await db.SaveChangesAsync(ct);
        }

        ControlesMovidos(log, movidos);
        return movidos;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "JOB-02: {Quantidade} sessões antigas removidas.")]
    private static partial void SessoesRemovidas(ILogger log, int quantidade);

    [LoggerMessage(Level = LogLevel.Information, Message = "JOB-01: {Quantidade} controles movidos para a janela.")]
    private static partial void ControlesMovidos(ILogger log, int quantidade);

    [LoggerMessage(Level = LogLevel.Error, Message = "Job em segundo plano falhou.")]
    private static partial void FalhaJob(ILogger log, Exception ex);
}
