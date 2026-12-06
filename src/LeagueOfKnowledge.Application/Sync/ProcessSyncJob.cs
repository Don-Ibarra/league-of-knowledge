using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Sync;
using MediatR;

namespace LeagueOfKnowledge.Application.Sync;

/// <summary>
/// Ejecuta un job de sincronización (RF-02, RF-04, RF-05). Lo invoca el worker en segundo plano.
/// Es idempotente y reanudable: saltea las partidas ya guardadas y continúa un job que quedó en <c>Running</c>.
/// </summary>
public sealed record ProcessSyncJobCommand(Guid SyncJobId) : IRequest;

public sealed class ProcessSyncJobHandler(
    IRiotGateway riot,
    IMatchPayloadParser parser,
    IAccountRepository accounts,
    IMatchRepository matches,
    ISyncJobRepository jobs,
    IUnitOfWork unitOfWork,
    IReportCache reportCache,
    IClock clock) : IRequestHandler<ProcessSyncJobCommand>
{
    public const int PageSize = 100;
    public const string InvalidApiKeyReason = "La clave de Riot es inválida o está vencida.";
    public const string ClientMisconfiguredReason =
        "Riot rechazó el pedido por un error de configuración del cliente (no es un problema de la clave).";
    public const string RiotUnavailableReason =
        "Riot no respondió al listar las partidas, aun después de reintentar. Probá sincronizar de nuevo en unos minutos.";

    public static readonly TimeSpan HistoryWindow = TimeSpan.FromDays(365);

    private static readonly Queue[] RankedQueues = [Queue.Solo, Queue.Flex];

    public async Task Handle(ProcessSyncJobCommand request, CancellationToken cancellationToken)
    {
        var job = await jobs.GetAsync(request.SyncJobId, cancellationToken)
            ?? throw new NotFoundException("el job de sincronización", request.SyncJobId);
        if (!job.IsActive)
        {
            return;
        }

        var account = await accounts.GetAsync(job.AccountId, cancellationToken);
        if (account is null)
        {
            job.Fail("La cuenta ya no existe.", clock.UtcNow);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return;
        }

        if (job.Status == SyncStatus.Pending)
        {
            job.Start(clock.UtcNow);
        }

        // Una OperationCanceledException (apagado del host) no se captura: el job queda Running y se reanuda (ADR-005).
        try
        {
            var discovered = await DiscoverAsync(account, job.Mode, cancellationToken);
            var existing = await matches.GetExistingIdsAsync(discovered, cancellationToken);
            var missing = discovered.Where(id => !existing.Contains(id)).ToList();

            // Al reanudar, lo descubierto en la corrida anterior ya está contado: solo se suma lo que apareció después.
            var newlyDiscovered = missing.Count - job.Remaining;
            if (newlyDiscovered > 0)
            {
                job.RegisterDiscovered(newlyDiscovered);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);

            foreach (var matchId in missing)
            {
                await DownloadAsync(job, matchId, cancellationToken);

                // Una transacción por partida (§10.2): payload crudo, tablas derivadas y progreso del job.
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            await UpdateRankAsync(account, cancellationToken);
            account.MarkSynced(clock.UtcNow);
            job.Complete(clock.UtcNow);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            reportCache.Invalidate(account.Id);
        }
        catch (RiotGatewayException exception)
        {
            // Las fallas por partida y del rango se manejan adentro; lo que llega acá corta la sincronización.
            // El motivo es un texto fijo: el mensaje de la excepción tiene rutas de Riot que no son para el usuario.
            job.Fail(
                exception.Failure switch
                {
                    RiotFailure.InvalidApiKey => InvalidApiKeyReason,
                    RiotFailure.ClientMisconfigured => ClientMisconfiguredReason,
                    _ => RiotUnavailableReason,
                },
                clock.UtcNow);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<IReadOnlyList<MatchId>> DiscoverAsync(TrackedAccount account, SyncMode mode, CancellationToken cancellationToken)
    {
        var since = clock.UtcNow - HistoryWindow;
        if (mode == SyncMode.Incremental
            && await matches.GetLatestStartForAccountAsync(account.PuuidHash, cancellationToken) is { } latest)
        {
            since = latest;
        }

        var ids = new List<MatchId>();
        var seen = new HashSet<MatchId>();
        foreach (var queue in RankedQueues)
        {
            for (var start = 0; ; start += PageSize)
            {
                var page = await riot.GetRankedMatchIdsAsync(account.Puuid, queue, since, start, PageSize, cancellationToken);
                ids.AddRange(page.Where(seen.Add));
                if (page.Count < PageSize)
                {
                    break;
                }
            }
        }

        return ids;
    }

    private async Task DownloadAsync(SyncJob job, MatchId matchId, CancellationToken cancellationToken)
    {
        try
        {
            var matchJson = await riot.GetMatchJsonAsync(matchId, cancellationToken);
            var timelineJson = await riot.GetTimelineJsonAsync(matchId, cancellationToken);
            var match = parser.Parse(matchJson, timelineJson);

            matches.Add(match, matchJson, timelineJson, clock.UtcNow);
            job.RegisterDownloaded();
        }
        catch (RiotGatewayException exception) when (exception.Failure is RiotFailure.Unavailable or RiotFailure.NotFound)
        {
            job.RegisterFailure();
        }
        catch (DomainException)
        {
            // Payload que no cumple las invariantes del dominio: se cuenta como error y se sigue con las demás.
            job.RegisterFailure();
        }
    }

    private async Task UpdateRankAsync(TrackedAccount account, CancellationToken cancellationToken)
    {
        try
        {
            var entries = await riot.GetRankEntriesAsync(account.Puuid, account.Platform, cancellationToken);
            foreach (var entry in entries)
            {
                account.AddRankSnapshot(new RankSnapshot(
                    entry.Queue, entry.Tier, entry.Division, entry.LeaguePoints, entry.Wins, entry.Losses, clock.UtcNow));
            }
        }
        catch (RiotGatewayException exception) when (exception.Failure is RiotFailure.Unavailable or RiotFailure.NotFound)
        {
            // El rango es secundario (RF-04): si League-V4 no responde, el historial descargado sigue siendo válido.
        }
    }
}
