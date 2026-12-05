using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Accounts;

/// <summary>Plataformas soportadas. Enum cerrado: nunca se arma un host de Riot con texto libre (OWASP API7).</summary>
public enum Platform
{
    LA1,
    LA2,
    NA1,
    BR1,
}

/// <summary>Cuenta cuyo historial se ingiere y analiza (aggregate root).</summary>
public sealed class TrackedAccount
{
    private readonly List<RankSnapshot> _rankSnapshots = [];

    private TrackedAccount(Guid id, Puuid puuid, RiotId riotId, Platform platform, DateTimeOffset registeredAt)
    {
        Id = id;
        Puuid = puuid;
        RiotId = riotId;
        Platform = platform;
        RegisteredAt = registeredAt;
    }

    public Guid Id { get; }

    public Puuid Puuid { get; }

    /// <summary>Hash con el que la cuenta aparece entre los participantes de sus partidas.</summary>
    public PuuidHash PuuidHash => PuuidHash.From(Puuid);

    public RiotId RiotId { get; }

    public Platform Platform { get; }

    public DateTimeOffset RegisteredAt { get; }

    public DateTimeOffset? LastSyncedAt { get; private set; }

    public IReadOnlyList<RankSnapshot> RankSnapshots => _rankSnapshots;

    public static TrackedAccount Register(Puuid puuid, RiotId riotId, Platform platform, DateTimeOffset now) =>
        new(Guid.NewGuid(), puuid, riotId, platform, now);

    public void AddRankSnapshot(RankSnapshot snapshot) => _rankSnapshots.Add(snapshot);

    public RankSnapshot? CurrentRank(Queue queue) =>
        _rankSnapshots.Where(s => s.Queue == queue).MaxBy(s => s.TakenAt);

    public void MarkSynced(DateTimeOffset at)
    {
        if (at < RegisteredAt)
        {
            throw new DomainValidationException(
                "TrackedAccount.SincronizacionAnterior",
                "La sincronización no puede ser anterior al registro de la cuenta.");
        }

        LastSyncedAt = at;
    }
}
