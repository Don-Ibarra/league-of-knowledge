using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Sync;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LeagueOfKnowledge.Infrastructure.Sync;

/// <summary>
/// Consume <see cref="SyncQueue"/> y ejecuta <see cref="ProcessSyncJobCommand"/> en un scope por job (ADR-005, §10.2).
/// La lógica vive en Application; acá solo están el ciclo de vida, la reanudación y el apagado limpio.
/// </summary>
internal sealed partial class SyncWorker(
    SyncQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<SyncWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await ResumeActiveJobsAsync(stoppingToken);

            await foreach (var syncJobId in queue.ReadAllAsync(stoppingToken))
            {
                await ProcessAsync(syncJobId, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Apagado del host: el job en curso queda Running y se re-encola al reiniciar, sin marcarlo Failed.
            LogStopping(logger);
        }
    }

    private async Task ResumeActiveJobsAsync(CancellationToken stoppingToken)
    {
        IReadOnlyList<Guid> active;
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var jobs = scope.ServiceProvider.GetRequiredService<ISyncJobRepository>();
            active = (await jobs.GetActiveAsync(stoppingToken)).OrderBy(j => j.CreatedAt).Select(j => j.Id).ToList();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Sin base no hay nada que reanudar; la API igual tiene que levantar (los health checks lo informan).
            LogResumeFailed(logger, exception);
            return;
        }

        foreach (var syncJobId in active)
        {
            await queue.EnqueueAsync(syncJobId, stoppingToken);
        }

        if (active.Count > 0)
        {
            LogResumed(logger, active.Count);
        }
    }

    private async Task ProcessAsync(Guid syncJobId, CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            await sender.Send(new ProcessSyncJobCommand(syncJobId), stoppingToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            // Un job que falla de forma inesperada no detiene el worker: queda activo y se reintenta al reiniciar.
            LogJobFailed(logger, syncJobId, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Se re-encolaron {Count} jobs de sincronización activos")]
    private static partial void LogResumed(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudieron leer los jobs activos para reanudarlos")]
    private static partial void LogResumeFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "El job de sincronización {SyncJobId} terminó con un error inesperado")]
    private static partial void LogJobFailed(ILogger logger, Guid syncJobId, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Worker de sincronización detenido por apagado del host")]
    private static partial void LogStopping(ILogger logger);
}
