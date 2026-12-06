using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Application.Abstractions;

/// <summary>Cuenta resuelta por Account-V1, con el Riot ID canónico (mayúsculas y espacios como los guarda Riot).</summary>
public sealed record RiotAccount(Puuid Puuid, RiotId RiotId);

/// <summary>Una entrada de League-V4 para una cola ranked.</summary>
public sealed record RankEntry(Queue Queue, Tier Tier, Division? Division, int LeaguePoints, int Wins, int Losses);

public enum RiotFailure
{
    /// <summary>El recurso no existe (404).</summary>
    NotFound,

    /// <summary><c>403</c> de Riot: la clave es inválida o venció. No tiene sentido seguir.</summary>
    InvalidApiKey,

    /// <summary><c>403</c> de Cloudflare (<c>error code: 1010</c>): problema de configuración del cliente, no de la clave.</summary>
    ClientMisconfigured,

    /// <summary>Riot no respondió bien después de los reintentos (5xx, timeouts, 429 persistente).</summary>
    Unavailable,
}

public sealed class RiotGatewayException(RiotFailure failure, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public RiotFailure Failure { get; } = failure;
}

/// <summary>
/// Acceso a la API de Riot (§10.1). La implementación se encarga de hosts, rate limit, reintentos y
/// <c>User-Agent</c>; las fallas llegan como <see cref="RiotGatewayException"/>.
/// </summary>
public interface IRiotGateway
{
    /// <summary>Null si el Riot ID no existe.</summary>
    Task<RiotAccount?> FindAccountAsync(RiotId riotId, CancellationToken cancellationToken);

    /// <summary>Una página de IDs de Match-V5 (<c>start</c>, <c>count</c>) de una cola, desde <paramref name="startTime"/>.</summary>
    Task<IReadOnlyList<MatchId>> GetRankedMatchIdsAsync(
        Puuid puuid, Queue queue, DateTimeOffset startTime, int start, int count, CancellationToken cancellationToken);

    /// <summary>JSON crudo de Match-V5; se guarda tal cual (ADR-008).</summary>
    Task<string> GetMatchJsonAsync(MatchId matchId, CancellationToken cancellationToken);

    /// <summary>JSON crudo de Timeline-V5, o null si Riot no la tiene (404).</summary>
    Task<string?> GetTimelineJsonAsync(MatchId matchId, CancellationToken cancellationToken);

    Task<IReadOnlyList<RankEntry>> GetRankEntriesAsync(Puuid puuid, Platform platform, CancellationToken cancellationToken);
}

/// <summary>
/// Convierte los payloads de Riot en un <see cref="Match"/> de dominio. Separado del gateway para que
/// la decisión de qué hacer sin timeline quede en Application y el mapeo del JSON en Infrastructure.
/// </summary>
public interface IMatchPayloadParser
{
    /// <exception cref="Domain.Common.DomainException">Si el payload no cumple las invariantes de <see cref="Match"/>.</exception>
    Match Parse(string matchJson, string? timelineJson);
}
