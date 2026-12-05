using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Analysis;

public sealed record RoleProfile(Role? Principal, IReadOnlyList<Role> Secondary, IReadOnlyDictionary<Role, int> GamesByRole)
{
    public RoleKind? KindOf(Role role) =>
        role == Principal ? RoleKind.Principal
        : Secondary.Contains(role) ? RoleKind.Secundario
        : null;
}

/// <summary>Rol principal: el de más partidas válidas; ante un empate, el jugado más recientemente.</summary>
public static class RoleProfiler
{
    public static RoleProfile Profile(IEnumerable<AccountMatch> games)
    {
        var ranking = games
            .Where(g => !g.Match.IsRemake && g.Role is not null)
            .GroupBy(g => g.Role!.Value)
            .Select(g => (Role: g.Key, Games: g.Count(), LastPlayed: g.Max(x => x.Match.StartedAt)))
            .OrderByDescending(r => r.Games)
            .ThenByDescending(r => r.LastPlayed)
            .ToList();

        return new RoleProfile(
            ranking.Count > 0 ? ranking[0].Role : null,
            ranking.Skip(1).Select(r => r.Role).ToList(),
            ranking.ToDictionary(r => r.Role, r => r.Games));
    }
}
