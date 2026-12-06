namespace LeagueOfKnowledge.Application.Abstractions;

/// <summary>Cola de jobs de sincronización que consume el worker en segundo plano (ADR-005).</summary>
public interface ISyncQueue
{
    ValueTask EnqueueAsync(Guid syncJobId, CancellationToken cancellationToken);
}

/// <summary>
/// Cache de reportes por cuenta (RF-12 CA4). <see cref="Invalidate"/> descarta todo lo de la cuenta,
/// así un reporte nunca sobrevive a una sincronización nueva.
/// </summary>
public interface IReportCache
{
    Task<T> GetOrCreateAsync<T>(Guid accountId, string key, Func<CancellationToken, Task<T>> factory, CancellationToken cancellationToken);

    void Invalidate(Guid accountId);

    /// <summary>Para cambios que afectan a todas las cuentas, como el catálogo de campeones.</summary>
    void InvalidateAll();
}
