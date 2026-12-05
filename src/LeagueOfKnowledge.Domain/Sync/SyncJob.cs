using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Sync;

public enum SyncMode
{
    Initial,
    Incremental,
}

public enum SyncStatus
{
    Pending,
    Running,
    Completed,
    Failed,
}

/// <summary>
/// Trabajo de sincronización de una cuenta (aggregate root). Máquina de estados:
/// <c>Pending → Running → Completed | Failed</c>; también <c>Pending → Failed</c>.
/// Completed y Failed son terminales.
/// </summary>
public sealed class SyncJob
{
    private SyncJob(Guid id, Guid accountId, SyncMode mode, DateTimeOffset createdAt)
    {
        Id = id;
        AccountId = accountId;
        Mode = mode;
        CreatedAt = createdAt;
    }

    public Guid Id { get; }

    public Guid AccountId { get; }

    public SyncMode Mode { get; }

    public SyncStatus Status { get; private set; } = SyncStatus.Pending;

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? FinishedAt { get; private set; }

    public int Discovered { get; private set; }

    public int Downloaded { get; private set; }

    /// <summary>Partidas que no se pudieron descargar (spec: <c>Failed</c>).</summary>
    public int FailedMatches { get; private set; }

    public string? FailureReason { get; private set; }

    public int Remaining => Discovered - Downloaded - FailedMatches;

    /// <summary>RF-02 CA6: solo puede haber un job activo por cuenta.</summary>
    public bool IsActive => Status is SyncStatus.Pending or SyncStatus.Running;

    public static SyncJob Create(Guid accountId, SyncMode mode, DateTimeOffset now) =>
        new(Guid.NewGuid(), accountId, mode, now);

    public void Start(DateTimeOffset now)
    {
        EnsureStatus(SyncStatus.Pending, nameof(Start));
        Status = SyncStatus.Running;
        StartedAt = now;
    }

    public void RegisterDiscovered(int count)
    {
        if (count < 0)
        {
            throw new DomainValidationException("SyncJob.ContadorNegativo", "La cantidad de partidas descubiertas no puede ser negativa.");
        }

        EnsureStatus(SyncStatus.Running, nameof(RegisterDiscovered));
        Discovered += count;
    }

    public void RegisterDownloaded()
    {
        EnsureCanProcessOneMore(nameof(RegisterDownloaded));
        Downloaded++;
    }

    public void RegisterFailure()
    {
        EnsureCanProcessOneMore(nameof(RegisterFailure));
        FailedMatches++;
    }

    public void Complete(DateTimeOffset now)
    {
        EnsureStatus(SyncStatus.Running, nameof(Complete));
        Status = SyncStatus.Completed;
        FinishedAt = now;
    }

    public void Fail(string reason, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainValidationException("SyncJob.MotivoRequerido", "Un job fallido necesita un motivo legible.");
        }

        if (!IsActive)
        {
            throw Transition(nameof(Fail));
        }

        Status = SyncStatus.Failed;
        FailureReason = reason;
        FinishedAt = now;
    }

    private void EnsureCanProcessOneMore(string operation)
    {
        EnsureStatus(SyncStatus.Running, operation);
        if (Remaining <= 0)
        {
            throw new InvalidStateTransitionException(
                "SyncJob.SinPartidasPendientes",
                "No se pueden procesar más partidas que las descubiertas.");
        }
    }

    private void EnsureStatus(SyncStatus expected, string operation)
    {
        if (Status != expected)
        {
            throw Transition(operation);
        }
    }

    private InvalidStateTransitionException Transition(string operation) =>
        new("SyncJob.TransicionInvalida", $"No se puede ejecutar {operation} con el job en estado {Status}.");
}
