using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Matches;

/// <summary>Partida ranked terminada (aggregate root inmutable: una vez descargada no cambia).</summary>
public sealed class Match
{
    /// <summary>Por debajo de esta duración la partida se considera remake (RF-07 CA4).</summary>
    public static readonly TimeSpan RemakeThreshold = TimeSpan.FromSeconds(300);

    private Match(
        MatchId id,
        Queue queue,
        PatchVersion patch,
        DateTimeOffset startedAt,
        TimeSpan duration,
        bool isRemake,
        bool hasTimeline,
        IReadOnlyList<ParticipantPerformance> participants)
    {
        Id = id;
        Queue = queue;
        Patch = patch;
        StartedAt = startedAt;
        Duration = duration;
        IsRemake = isRemake;
        HasTimeline = hasTimeline;
        Participants = participants;
    }

    public MatchId Id { get; }

    public Queue Queue { get; }

    public PatchVersion Patch { get; }

    public DateTimeOffset StartedAt { get; }

    public TimeSpan Duration { get; }

    /// <summary>Un remake no entra en ningún cálculo (§6.5, regla 1).</summary>
    public bool IsRemake { get; }

    public bool HasTimeline { get; }

    public IReadOnlyList<ParticipantPerformance> Participants { get; }

    public static Match Create(
        MatchId id,
        Queue queue,
        PatchVersion patch,
        DateTimeOffset startedAt,
        TimeSpan duration,
        bool endedInEarlySurrender,
        bool hasTimeline,
        IEnumerable<ParticipantPerformance> participants)
    {
        var list = participants.OrderBy(p => p.ParticipantId).ToList().AsReadOnly();

        if (duration <= TimeSpan.Zero)
        {
            throw new DomainValidationException("Match.Duracion", "La duración de la partida debe ser positiva.");
        }

        if (list.Count != 10 || list.Select(p => p.ParticipantId).Distinct().Count() != 10)
        {
            throw new DomainValidationException("Match.Participantes", "Una partida tiene exactamente 10 participantes con ids del 1 al 10.");
        }

        var teams = list.GroupBy(p => p.Team).ToList();
        if (teams.Count != 2 || teams.Any(t => t.Count() != 5))
        {
            throw new DomainValidationException("Match.Equipos", "Cada equipo tiene 5 participantes.");
        }

        if (teams.Any(t => t.Select(p => p.Win).Distinct().Count() != 1) || teams.Count(t => t.First().Win) != 1)
        {
            throw new DomainValidationException("Match.Resultado", "Gana exactamente un equipo y todos sus integrantes comparten el resultado.");
        }

        if (!hasTimeline && list.Any(p => p.Timeline is not null))
        {
            throw new DomainValidationException(
                "Match.TimelineInconsistente",
                "Una partida sin timeline no puede tener estadísticas de timeline.");
        }

        var isRemake = endedInEarlySurrender || duration < RemakeThreshold;
        return new Match(id, queue, patch, startedAt, duration, isRemake, hasTimeline, list);
    }

    public ParticipantPerformance? FindParticipant(PuuidHash puuidHash) =>
        Participants.FirstOrDefault(p => p.PuuidHash == puuidHash);
}
