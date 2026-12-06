using System.ComponentModel.DataAnnotations;
using LeagueOfKnowledge.Application.Common;
using Domain = LeagueOfKnowledge.Domain;

namespace LeagueOfKnowledge.Api.Contracts;

// Enums propios del contrato HTTP: los controllers no exponen tipos de Domain (ADR-001) y el
// OpenAPI documenta los valores aceptados. Los nombres coinciden con los del dominio.

/// <summary>Región de plataforma de Riot (OWASP API7: solo valores de este enum, nunca un host libre).</summary>
public enum PlatformCode
{
    LA1,
    LA2,
    NA1,
    BR1,
}

public enum RoleCode
{
    Top,
    Jungle,
    Mid,
    Bottom,
    Support,
}

public enum SyncModeCode
{
    Initial,
    Incremental,
}

/// <param name="RiotId">Riot ID completo, por ejemplo <c>DON IBARRA#TAXI</c>.</param>
/// <param name="Platform">Región de plataforma de la cuenta.</param>
public sealed record RegisterAccountRequest([Required] string RiotId, [Required] PlatformCode? Platform);

/// <param name="Question">Pregunta sobre la cuenta, de hasta 500 caracteres.</param>
public sealed record AskRequest([Required] string Question);

/// <summary>Filtros comunes de las consultas de análisis (§9.1): <c>queue=solo|flex|all</c>, <c>from</c> y <c>to</c> en ISO 8601.</summary>
public sealed record AnalysisQuery
{
    public QueueFilter Queue { get; init; } = QueueFilter.All;

    public DateTimeOffset? From { get; init; }

    /// <summary>Excluyente.</summary>
    public DateTimeOffset? To { get; init; }

    public AnalysisFilter ToFilter() => new(Queue, From, To);
}

internal static class ContractMapping
{
    public static Domain.Accounts.Platform ToDomain(this PlatformCode platform) => Parse<Domain.Accounts.Platform>(platform);

    public static Domain.Matches.Role ToDomain(this RoleCode role) => Parse<Domain.Matches.Role>(role);

    public static Domain.Sync.SyncMode ToDomain(this SyncModeCode mode) => Parse<Domain.Sync.SyncMode>(mode);

    private static TDomain Parse<TDomain>(Enum value)
        where TDomain : struct, Enum =>
        Enum.Parse<TDomain>(value.ToString());
}
