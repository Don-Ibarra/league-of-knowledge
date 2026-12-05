using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Analysis;

/// <summary>Resuelve el rival de línea (ADR-006): mismo rol, equipo contrario, y tiene que ser único.</summary>
public static class LaneOpponentResolver
{
    public static ParticipantPerformance? Resolve(Match match, ParticipantPerformance participant)
    {
        if (participant.Role is null)
        {
            return null;
        }

        var candidates = match.Participants
            .Where(p => p.Team != participant.Team && p.Role == participant.Role)
            .Take(2)
            .ToList();

        return candidates.Count == 1 ? candidates[0] : null;
    }
}

/// <summary>Una partida vista desde la cuenta analizada: su desempeño y el de su rival de línea, si lo hay.</summary>
public sealed record AccountMatch(Match Match, ParticipantPerformance Self, ParticipantPerformance? LaneOpponent)
{
    public Role? Role => Self.Role;

    public bool Win => Self.Win;

    /// <summary>Null si la cuenta no jugó esa partida.</summary>
    public static AccountMatch? Of(Match match, PuuidHash account) =>
        match.FindParticipant(account) is { } self
            ? new AccountMatch(match, self, LaneOpponentResolver.Resolve(match, self))
            : null;
}
