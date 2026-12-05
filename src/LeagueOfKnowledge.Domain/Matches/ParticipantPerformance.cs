using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Matches;

/// <summary>Desempeño de uno de los 10 participantes de una partida (entidad dentro de <see cref="Match"/>).</summary>
public sealed class ParticipantPerformance
{
    public ParticipantPerformance(
        int participantId,
        PuuidHash puuidHash,
        TeamSide team,
        Role? role,
        int championId,
        bool win,
        PerformanceStats stats,
        LaneTimelineStats? timeline)
    {
        if (participantId is < 1 or > 10)
        {
            throw new DomainValidationException("ParticipantPerformance.Id", "El id de participante debe estar entre 1 y 10.");
        }

        if (championId <= 0)
        {
            throw new DomainValidationException("ParticipantPerformance.Campeon", "El id de campeón debe ser positivo.");
        }

        stats.EnsureValid();

        ParticipantId = participantId;
        PuuidHash = puuidHash;
        Team = team;
        Role = role;
        ChampionId = championId;
        Win = win;
        Stats = stats;
        Timeline = timeline;
    }

    public int ParticipantId { get; }

    /// <summary>SHA-256 del PUUID: el de terceros nunca se guarda en claro (ADR-008).</summary>
    public PuuidHash PuuidHash { get; }

    public TeamSide Team { get; }

    /// <summary>Null si <c>teamPosition</c> vino vacío (solo pasa en remakes, spike S-03).</summary>
    public Role? Role { get; }

    public int ChampionId { get; }

    public bool Win { get; }

    public PerformanceStats Stats { get; }

    public LaneTimelineStats? Timeline { get; }
}
