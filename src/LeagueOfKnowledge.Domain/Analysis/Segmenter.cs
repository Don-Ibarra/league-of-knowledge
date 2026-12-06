using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Analysis;

public sealed record SegmentStats(Segment Segment, WinRate WinRate, int RequiredGames)
{
    public int NetWins => WinRate.NetWins;

    public bool IsSampleSufficient => WinRate.Games >= RequiredGames;
}

public sealed class SegmentationReport
{
    private readonly IReadOnlyDictionary<Segment, IReadOnlyList<AccountMatch>> _games;

    internal SegmentationReport(
        IReadOnlyDictionary<Segment, IReadOnlyList<AccountMatch>> games,
        SampleThresholds thresholds,
        RoleProfile roleProfile,
        int validGames,
        int netWins,
        int remakesExcluded,
        int unclassifiable)
    {
        _games = games;
        Stats = games
            .Select(g => new SegmentStats(g.Key, new WinRate(g.Value.Count(x => x.Win), g.Value.Count), thresholds.RequiredGames(g.Key)))
            .ToList();
        RoleProfile = roleProfile;
        ValidGames = validGames;
        NetWins = netWins;
        RemakesExcluded = remakesExcluded;
        Unclassifiable = unclassifiable;
    }

    public IReadOnlyList<SegmentStats> Stats { get; }

    public RoleProfile RoleProfile { get; }

    /// <summary>Partidas que entran en los cálculos: sin remakes y con rol.</summary>
    public int ValidGames { get; }

    /// <summary>Victorias − derrotas de las partidas válidas (§6.5, regla 6).</summary>
    public int NetWins { get; }

    public int RemakesExcluded { get; }

    /// <summary>Partidas válidas sin <c>teamPosition</c> utilizable (RF-07 CA3).</summary>
    public int Unclassifiable { get; }

    public SegmentStats? StatsFor(Segment segment) => Stats.FirstOrDefault(s => s.Segment == segment);

    public IReadOnlyList<AccountMatch> GamesFor(Segment segment) => _games.TryGetValue(segment, out var games) ? games : [];
}

/// <summary>
/// Separa la cuenta por contexto (RF-07): rol, clase dentro del rol, cola y rol principal/secundario,
/// opcionalmente dentro de un período. Los remakes se excluyen antes de clasificar por rol: son los únicos
/// que traen <c>teamPosition</c> vacío (spike S-03) y no deben inflar los "no clasificables".
/// </summary>
public sealed class Segmenter(SampleThresholds thresholds)
{
    public SegmentationReport Segment(
        IEnumerable<Match> matches,
        PuuidHash account,
        Func<int, Role, ChampionClass?> championClassOf,
        Period? period = null)
    {
        var accountGames = matches
            .Where(m => period is null || period.Contains(m.StartedAt))
            .Select(m => AccountMatch.Of(m, account))
            .OfType<AccountMatch>()
            .ToList();

        var withoutRemakes = accountGames.Where(g => !g.Match.IsRemake).ToList();
        var valid = withoutRemakes.Where(g => g.Role is not null).ToList();
        var profile = RoleProfiler.Profile(valid);

        var groups = new Dictionary<Segment, List<AccountMatch>>();
        void Add(Segment segment, AccountMatch game)
        {
            if (!groups.TryGetValue(segment, out var list))
            {
                groups[segment] = list = [];
            }

            list.Add(game);
        }

        foreach (var game in valid)
        {
            var role = game.Role!.Value;
            Add(new Segment(Role: role, Period: period), game);
            Add(new Segment(Queue: game.Match.Queue, Period: period), game);

            if (championClassOf(game.Self.ChampionId, role) is { } championClass)
            {
                Add(new Segment(Role: role, ChampionClass: championClass, Period: period), game);
            }

            if (profile.KindOf(role) is { } kind)
            {
                Add(new Segment(RoleKind: kind, Period: period), game);
            }
        }

        var wins = valid.Count(g => g.Win);
        return new SegmentationReport(
            groups.ToDictionary(g => g.Key, g => (IReadOnlyList<AccountMatch>)g.Value),
            thresholds,
            profile,
            valid.Count,
            netWins: wins - (valid.Count - wins),
            remakesExcluded: accountGames.Count - withoutRemakes.Count,
            unclassifiable: withoutRemakes.Count - valid.Count);
    }
}
