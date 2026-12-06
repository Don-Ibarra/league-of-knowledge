using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Analysis;

/// <summary>Clasificación de un campeón en el pool (RF-10 CA2).</summary>
public enum ChampionTier
{
    /// <summary>Límite inferior de Wilson por encima de 50 %.</summary>
    Fuerte,

    /// <summary>Límite superior de Wilson por debajo de 50 %.</summary>
    Debil,

    /// <summary>Con muestra suficiente, el intervalo cruza 50 %.</summary>
    Neutral,

    /// <summary>Menos partidas que el mínimo de campeón (§6.6).</summary>
    SinEvidencia,
}

/// <summary>Winrate de las primeras y de las últimas <see cref="ChampionPoolAnalyzer.TrendWindow"/> partidas (RF-10 CA3).</summary>
public sealed record ChampionTrend(WinRate Earlier, WinRate Recent)
{
    public double Change => Recent.Value - Earlier.Value;
}

/// <param name="GoldAt15LaneDiff">Diferencia media de oro al 15 contra el rival; null sin partidas comparables.</param>
public sealed record ChampionPoolEntry(int ChampionId, WinRate WinRate, double? GoldAt15LaneDiff, int LaneDiffGames, ChampionTier Tier, ChampionTrend? Trend)
{
    public int NetWins => WinRate.NetWins;
}

public sealed record ChampionPool(Role Role, IReadOnlyList<ChampionPoolEntry> Champions, IReadOnlyList<Insight> Insights);

/// <summary>Pool de campeones de un rol (RF-10): números por campeón, clasificación, tendencia e insights de Pool y Tendencia.</summary>
public static class ChampionPoolAnalyzer
{
    public const int TrendWindow = 10;

    /// <summary>Cambio de winrate entre las primeras y las últimas partidas que vale un insight de Tendencia (20 puntos).</summary>
    public const double TrendChangeThreshold = 0.2;

    /// <param name="games">Todas las partidas de la cuenta: las de otros roles cuentan para el peso del segmento (R3).</param>
    public static ChampionPool Analyze(Role role, IEnumerable<AccountMatch> games, DateTimeOffset now, SampleThresholds? thresholds = null)
    {
        thresholds ??= SampleThresholds.Default;
        var valid = games.Where(g => !g.Match.IsRemake && g.Role is not null).ToList();
        var byChampion = valid
            .Where(g => g.Role == role)
            .GroupBy(g => g.Self.ChampionId)
            .Select(g => (Entry: Entry(g.Key, g.OrderBy(x => x.Match.StartedAt).ToList(), thresholds), Games: g.ToList()))
            .OrderByDescending(x => x.Entry.WinRate.Games)
            .ThenBy(x => x.Entry.ChampionId)
            .ToList();

        var insights = byChampion.SelectMany(x => Insights(role, x.Entry, x.Games, valid.Count, now, thresholds));
        return new ChampionPool(role, byChampion.Select(x => x.Entry).ToList(), InsightEngine.InPriorityOrder(insights).ToList());
    }

    private static ChampionPoolEntry Entry(int championId, List<AccountMatch> games, SampleThresholds thresholds)
    {
        var winRate = Rate(games);
        var diffs = LaneComparison.Diffs(games, MetricCatalog.Get(MetricId.GoldAt15));
        var tier = winRate.Games < thresholds.ChampionGames ? ChampionTier.SinEvidencia
            : winRate.WilsonLower > 0.5 ? ChampionTier.Fuerte
            : winRate.WilsonUpper < 0.5 ? ChampionTier.Debil
            : ChampionTier.Neutral;
        var trend = games.Count >= thresholds.ChampionTrendGames
            ? new ChampionTrend(Rate(games.Take(TrendWindow)), Rate(games.TakeLast(TrendWindow)))
            : null;

        return new ChampionPoolEntry(
            championId, winRate, diffs.Count == 0 ? null : diffs.Average(d => d.Diff), diffs.Count, tier, trend);
    }

    private static IEnumerable<Insight> Insights(
        Role role, ChampionPoolEntry entry, List<AccountMatch> games, int accountValidGames, DateTimeOffset now, SampleThresholds thresholds)
    {
        var segment = new Segment(Role: role, ChampionId: entry.ChampionId);
        var stats = new SegmentStats(segment, entry.WinRate, thresholds.RequiredGames(segment));
        int Priority(double effect) => InsightEngine.Priority(effect, games, accountValidGames, now);

        // R2: sin evidencia o neutral no hay afirmación de pool; la tabla ya muestra la clasificación.
        if (entry.Tier is ChampionTier.Fuerte or ChampionTier.Debil)
        {
            yield return new Insight(stats, InsightType.Pool, Priority(Math.Abs(entry.WinRate.Value - 0.5) * 2),
                InsightEvidence.ForSegment(stats), suggestsAbandoning: entry.Tier == ChampionTier.Debil);
        }

        if (entry.Trend is { } trend && Math.Abs(trend.Change) >= TrendChangeThreshold)
        {
            yield return new Insight(stats, InsightType.Tendencia, Priority(Math.Abs(trend.Change)),
                new InsightEvidence(entry.WinRate.Games, entry.WinRate, EarlierWinRate: trend.Earlier.Value, RecentWinRate: trend.Recent.Value));
        }
    }

    private static WinRate Rate(IEnumerable<AccountMatch> games)
    {
        var list = games.ToList();
        return new WinRate(list.Count(g => g.Win), list.Count);
    }
}
