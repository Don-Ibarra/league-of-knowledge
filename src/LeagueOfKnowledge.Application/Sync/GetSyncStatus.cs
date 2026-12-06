using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Sync;
using MediatR;

namespace LeagueOfKnowledge.Application.Sync;

/// <summary>RF-03: estado de una sincronización de la cuenta.</summary>
public sealed record GetSyncStatusQuery(Guid AccountId, Guid SyncJobId) : IRequest<SyncStatusDto>;

public sealed record SyncStatusDto(
    Guid SyncJobId,
    Guid AccountId,
    SyncMode Mode,
    SyncStatus Status,
    int Discovered,
    int Downloaded,
    int Failed,
    int Remaining,
    double? EstimatedSecondsRemaining,
    string? FailureReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt);

public sealed class GetSyncStatusHandler(ISyncJobRepository jobs, IClock clock) : IRequestHandler<GetSyncStatusQuery, SyncStatusDto>
{
    public async Task<SyncStatusDto> Handle(GetSyncStatusQuery request, CancellationToken cancellationToken)
    {
        // Un job de otra cuenta se informa como inexistente: no se revela que el id existe (OWASP API1).
        var job = await jobs.GetAsync(request.SyncJobId, cancellationToken);
        if (job is null || job.AccountId != request.AccountId)
        {
            throw new NotFoundException("el job de sincronización", request.SyncJobId);
        }

        return new SyncStatusDto(
            job.Id,
            job.AccountId,
            job.Mode,
            job.Status,
            job.Discovered,
            job.Downloaded,
            job.FailedMatches,
            job.Remaining,
            SyncEstimator.EstimateRemaining(job, clock.UtcNow)?.TotalSeconds,
            job.FailureReason,
            job.CreatedAt,
            job.StartedAt,
            job.FinishedAt);
    }
}

/// <summary>Estimación del tiempo restante de un job (RF-03 CA1).</summary>
public static class SyncEstimator
{
    /// <summary>Ritmo medido en el spike S-04: 100 partidas con timeline en 249,8 s.</summary>
    public static readonly TimeSpan MeasuredTimePerMatch = TimeSpan.FromSeconds(2.498);

    /// <summary>
    /// Con progreso usa el ritmo real del job; sin progreso, el medido en S-04. Null si todavía no se sabe
    /// cuántas partidas hay; cero si el job terminó.
    /// </summary>
    public static TimeSpan? EstimateRemaining(SyncJob job, DateTimeOffset now)
    {
        if (!job.IsActive)
        {
            return TimeSpan.Zero;
        }

        if (job.Discovered == 0)
        {
            return null;
        }

        var processed = job.Downloaded + job.FailedMatches;
        var perMatch = processed > 0 && job.StartedAt is { } startedAt && now > startedAt
            ? (now - startedAt) / processed
            : MeasuredTimePerMatch;

        return perMatch * job.Remaining;
    }
}
