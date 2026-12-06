using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Analysis;

public enum RoleKind
{
    Principal,
    Secundario,
}

/// <summary>Intervalo semiabierto [From, To).</summary>
public sealed record Period
{
    public Period(DateTimeOffset from, DateTimeOffset to)
    {
        if (from >= to)
        {
            throw new DomainValidationException("Period.Invalido", "El inicio del período debe ser anterior al fin.");
        }

        From = from;
        To = to;
    }

    public DateTimeOffset From { get; }

    public DateTimeOffset To { get; }

    public bool Contains(DateTimeOffset instant) => instant >= From && instant < To;
}

/// <summary>
/// Subconjunto de partidas definido por una combinación de dimensiones. Una dimensión nula no filtra.
/// La igualdad es estructural: dos segmentos con las mismas dimensiones son el mismo segmento.
/// <see cref="ChampionId"/> (pool, RF-10) y <see cref="OpponentClass"/> (clase del rival de línea, RF-11) se usan dentro de un rol.
/// </summary>
public sealed record Segment(
    Role? Role = null,
    ChampionClass? ChampionClass = null,
    Queue? Queue = null,
    RoleKind? RoleKind = null,
    Period? Period = null,
    int? ChampionId = null,
    ChampionClass? OpponentClass = null)
{
    public static Segment ForRole(Role role, Period? period = null) => new(Role: role, Period: period);

    /// <summary>Una clase propia o rival dentro de un rol: lleva el umbral de muestra de subsegmento (§6.6).</summary>
    public bool IsSubSegment => ChampionClass is not null || OpponentClass is not null;
}
