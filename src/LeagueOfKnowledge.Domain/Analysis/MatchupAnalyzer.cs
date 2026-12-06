using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Analysis;

/// <summary>Cómo rinde un campeón propio según la clase del rival de línea (RF-11 CA2).</summary>
public enum MatchupProfile
{
    /// <summary>Gana la mitad o más contra cada clase enfrentada seguido: se puede elegir temprano.</summary>
    Seguro,

    /// <summary>Gana la mitad o más contra unas clases y menos contra otras.</summary>
    DependeDelMatchup,

    /// <summary>Pierde más de lo que gana contra todas las clases enfrentadas seguido.</summary>
    SinVentaja,

    /// <summary>Menos partidas que el mínimo de campeón o menos de dos clases con partidas suficientes.</summary>
    SinEvidencia,
}

/// <param name="GoldAt15LaneDiff">Diferencia media de oro al 15 contra el rival; null sin timeline.</param>
public sealed record ClassMatchup(ChampionClass OpponentClass, WinRate WinRate, double? GoldAt15LaneDiff, int LaneDiffGames);

public sealed record ChampionMatchups(int ChampionId, WinRate WinRate, IReadOnlyList<ClassMatchup> ByOpponentClass, MatchupProfile Profile);

/// <param name="GamesWithoutOpponentClass">Partidas del rol sin rival de línea único o con un rival fuera del catálogo.</param>
public sealed record MatchupReport(
    Role Role,
    IReadOnlyList<ClassMatchup> ByOpponentClass,
    IReadOnlyList<ChampionMatchups> Champions,
    int GamesWithoutOpponentClass,
    IReadOnlyList<Insight> Insights);

/// <summary>
/// Rendimiento por clase del rival de línea (RF-11). La clase del rival se resuelve con el catálogo para su rol.
/// Spike S-01: Match-V5 no expone el orden de selección, así que no se habla de "pickear primero".
/// </summary>
public static class MatchupAnalyzer
{
    /// <summary>Partidas contra una clase para que cuente al decidir si un campeón es seguro o depende del matchup.</summary>
    public const int MinGamesPerClass = 3;

    /// <param name="games">Todas las partidas de la cuenta: las de otros roles cuentan para el peso del segmento (R3).</param>
    public static MatchupReport Analyze(
        Role role,
        IEnumerable<AccountMatch> games,
        Func<int, Role, ChampionClass?> championClassOf,
        DateTimeOffset now,
        SampleThresholds? thresholds = null)
    {
        thresholds ??= SampleThresholds.Default;
        var valid = games.Where(g => !g.Match.IsRemake && g.Role is not null).ToList();
        var roleGames = valid.Where(g => g.Role == role).ToList();
        var classified = roleGames
            .Select(g => (Game: g, Class: g.LaneOpponent is { } opponent ? championClassOf(opponent.ChampionId, role) : null))
            .Where(x => x.Class is not null)
            .Select(x => (x.Game, Class: x.Class!.Value))
            .ToList();

        var byClass = ByClass(classified);
        var champions = classified
            .GroupBy(x => x.Game.Self.ChampionId)
            .Select(g => Champion(g.Key, g.ToList(), thresholds))
            .OrderByDescending(c => c.WinRate.Games)
            .ThenBy(c => c.ChampionId)
            .ToList();

        var insights = ClassInsights(role, byClass, classified, valid.Count, now, thresholds)
            .Concat(ChampionInsights(role, champions, classified, valid.Count, now, thresholds));
        return new MatchupReport(
            role, byClass, champions, roleGames.Count - classified.Count, InsightEngine.InPriorityOrder(insights).ToList());
    }

    private static List<ClassMatchup> ByClass(IEnumerable<(AccountMatch Game, ChampionClass Class)> games) =>
        games
            .GroupBy(x => x.Class)
            .Select(g =>
            {
                var list = g.Select(x => x.Game).ToList();
                var diffs = LaneComparison.Diffs(list, MetricCatalog.Get(MetricId.GoldAt15));
                return new ClassMatchup(g.Key, Rate(list), diffs.Count == 0 ? null : diffs.Average(d => d.Diff), diffs.Count);
            })
            .OrderByDescending(c => c.WinRate.Games)
            .ThenBy(c => c.OpponentClass)
            .ToList();

    private static ChampionMatchups Champion(int championId, List<(AccountMatch Game, ChampionClass Class)> games, SampleThresholds thresholds)
    {
        var byClass = ByClass(games);
        var winRate = Rate(games.Select(x => x.Game));
        var frequent = byClass.Where(c => c.WinRate.Games >= MinGamesPerClass).ToList();
        var profile = winRate.Games < thresholds.ChampionGames || frequent.Count < 2 ? MatchupProfile.SinEvidencia
            : frequent.All(c => c.WinRate.Value >= 0.5) ? MatchupProfile.Seguro
            : frequent.All(c => c.WinRate.Value < 0.5) ? MatchupProfile.SinVentaja
            : MatchupProfile.DependeDelMatchup;
        return new ChampionMatchups(championId, winRate, byClass, profile);
    }

    // R2: solo clases rivales con muestra de subsegmento y un intervalo que no cruce 50 %. Nunca sugieren abandonar (R1).
    private static IEnumerable<Insight> ClassInsights(
        Role role,
        List<ClassMatchup> byClass,
        List<(AccountMatch Game, ChampionClass Class)> games,
        int accountValidGames,
        DateTimeOffset now,
        SampleThresholds thresholds)
    {
        foreach (var matchup in byClass)
        {
            var segment = new Segment(Role: role, OpponentClass: matchup.OpponentClass);
            var stats = new SegmentStats(segment, matchup.WinRate, thresholds.RequiredGames(segment));
            if (!stats.IsSampleSufficient || (matchup.WinRate.WilsonLower <= 0.5 && matchup.WinRate.WilsonUpper >= 0.5))
            {
                continue;
            }

            var classGames = games.Where(x => x.Class == matchup.OpponentClass).Select(x => x.Game).ToList();
            yield return new Insight(stats, InsightType.Matchup,
                InsightEngine.Priority(Math.Abs(matchup.WinRate.Value - 0.5) * 2, classGames, accountValidGames, now),
                InsightEvidence.ForSegment(stats));
        }
    }

    private static IEnumerable<Insight> ChampionInsights(
        Role role,
        List<ChampionMatchups> champions,
        List<(AccountMatch Game, ChampionClass Class)> games,
        int accountValidGames,
        DateTimeOffset now,
        SampleThresholds thresholds)
    {
        foreach (var champion in champions.Where(c => c.Profile is MatchupProfile.Seguro or MatchupProfile.DependeDelMatchup))
        {
            var segment = new Segment(Role: role, ChampionId: champion.ChampionId);
            var stats = new SegmentStats(segment, champion.WinRate, thresholds.RequiredGames(segment));
            var championGames = games.Where(x => x.Game.Self.ChampionId == champion.ChampionId).Select(x => x.Game).ToList();
            var frequent = champion.ByOpponentClass.Where(c => c.WinRate.Games >= MinGamesPerClass).ToList();

            if (champion.Profile == MatchupProfile.Seguro)
            {
                yield return new Insight(stats, InsightType.Matchup,
                    InsightEngine.Priority(Math.Abs(champion.WinRate.Value - 0.5) * 2, championGames, accountValidGames, now),
                    InsightEvidence.ForSegment(stats));
                continue;
            }

            var strongest = frequent.OrderByDescending(c => c.WinRate.Value).ThenByDescending(c => c.WinRate.Games).ThenBy(c => c.OpponentClass).First();
            var weakest = frequent.OrderBy(c => c.WinRate.Value).ThenByDescending(c => c.WinRate.Games).ThenBy(c => c.OpponentClass).First();
            yield return new Insight(stats, InsightType.Matchup,
                InsightEngine.Priority(strongest.WinRate.Value - weakest.WinRate.Value, championGames, accountValidGames, now),
                InsightEvidence.ForSegment(stats) with { Strongest = strongest, Weakest = weakest });
        }
    }

    private static WinRate Rate(IEnumerable<AccountMatch> games)
    {
        var list = games.ToList();
        return new WinRate(list.Count(g => g.Win), list.Count);
    }
}
