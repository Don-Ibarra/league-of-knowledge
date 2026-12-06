using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Sync;

namespace LeagueOfKnowledge.Application.Abstractions;

/// <summary>Confirma en una sola transacción los cambios registrados en los repositorios.</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IAccountRepository
{
    Task<TrackedAccount?> GetAsync(Guid accountId, CancellationToken cancellationToken);

    Task<TrackedAccount?> FindByPuuidAsync(Puuid puuid, CancellationToken cancellationToken);

    void Add(TrackedAccount account);
}

/// <summary>Filtro de partidas: <see cref="From"/> incluido y <see cref="To"/> excluido, como <c>Period</c>.</summary>
public sealed record MatchFilter(Queue? Queue = null, DateTimeOffset? From = null, DateTimeOffset? To = null);

public interface IMatchRepository
{
    /// <summary>Partidas donde jugó la cuenta, sin los payloads crudos.</summary>
    Task<IReadOnlyList<Match>> GetForAccountAsync(PuuidHash account, MatchFilter filter, CancellationToken cancellationToken);

    /// <summary>De los IDs dados, los que ya están guardados (idempotencia de la ingesta, RF-02 CA5).</summary>
    Task<IReadOnlySet<MatchId>> GetExistingIdsAsync(IReadOnlyCollection<MatchId> matchIds, CancellationToken cancellationToken);

    /// <summary>Inicio de la partida más reciente de la cuenta (RF-05), o null si no tiene historial.</summary>
    Task<DateTimeOffset?> GetLatestStartForAccountAsync(PuuidHash account, CancellationToken cancellationToken);

    /// <summary>Registra la partida y su payload crudo; se confirman juntos en el próximo <see cref="IUnitOfWork.SaveChangesAsync"/>.</summary>
    void Add(Match match, string matchJson, string? timelineJson, DateTimeOffset downloadedAt);
}

public interface ISyncJobRepository
{
    Task<SyncJob?> GetAsync(Guid syncJobId, CancellationToken cancellationToken);

    /// <summary>El job <c>Pending</c> o <c>Running</c> de la cuenta, si lo hay (RF-02 CA6).</summary>
    Task<SyncJob?> GetActiveForAccountAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>Todos los jobs sin terminar, para re-encolarlos al iniciar (ADR-005).</summary>
    Task<IReadOnlyList<SyncJob>> GetActiveAsync(CancellationToken cancellationToken);

    void Add(SyncJob syncJob);
}

public interface IChampionRepository
{
    /// <summary>Campeones guardados y overrides, listos para resolver la clase según el rol.</summary>
    Task<ChampionClassCatalog> GetClassCatalogAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<ChampionClassOverride>> GetOverridesAsync(CancellationToken cancellationToken);

    /// <summary>Inserta o actualiza los campeones de una versión de Data Dragon.</summary>
    Task UpsertAsync(IReadOnlyList<Champion> champions, string version, CancellationToken cancellationToken);
}
