using LeagueOfKnowledge.Domain.Analysis;

namespace LeagueOfKnowledge.Domain.Insights;

/// <summary>
/// Genera los insights de Fortaleza, Ajuste y MuestraInsuficiente por rol y por clase dentro del rol (RF-12),
/// aplicando R1–R4. Los de Pool, Tendencia y Matchup los generan <see cref="ChampionPoolAnalyzer"/> y
/// <see cref="MatchupAnalyzer"/> con la misma prioridad (R3) y el mismo orden.
/// </summary>
public static class InsightEngine
{
    public const int MaxAdjustmentsPerRole = 3;

    /// <summary>Diferencia relativa mínima contra el rival de línea para afirmar algo sobre una métrica.</summary>
    public const double MinRelativeLaneDiff = 0.10;

    public static readonly TimeSpan RecencyWindow = TimeSpan.FromDays(30);

    // R3: el tamaño del efecto domina; el peso en la cuenta y la recencia desempatan entre efectos parecidos.
    private const double EffectWeight = 0.60;
    private const double ShareWeight = 0.25;
    private const double RecencyWeight = 0.15;

    public static IReadOnlyList<Insight> Generate(SegmentationReport report, DateTimeOffset now)
    {
        var candidates = new List<Insight>();

        foreach (var stats in report.Stats.Where(s => s.Segment.Role is not null))
        {
            var games = report.GamesFor(stats.Segment);
            int Priority(double effect) => InsightEngine.Priority(effect, games, report.ValidGames, now);

            if (!stats.IsSampleSufficient)
            {
                candidates.Add(new Insight(stats, InsightType.MuestraInsuficiente, Priority(0), InsightEvidence.ForSegment(stats)));
                continue;
            }

            var winRateEffect = Math.Abs(stats.WinRate.Value - 0.5) * 2;
            if (stats.NetWins > 0)
            {
                candidates.Add(new Insight(stats, InsightType.Fortaleza, Priority(winRateEffect), InsightEvidence.ForSegment(stats)));
            }
            else if (stats.WinRate.WilsonUpper < 0.5)
            {
                candidates.Add(new Insight(stats, InsightType.Ajuste, Priority(winRateEffect), InsightEvidence.ForSegment(stats),
                    suggestsAbandoning: true));
            }

            if (!stats.Segment.IsSubSegment)
            {
                candidates.AddRange(LaneInsights(stats, games, Priority));
            }
        }

        var ranked = InPriorityOrder(candidates)
            .GroupBy(i => (i.Type, i.Segment.Role))
            .SelectMany(g => g.Key.Type == InsightType.Ajuste ? g.Take(MaxAdjustmentsPerRole) : g);
        return InPriorityOrder(ranked).ToList();
    }

    /// <summary>R3: prioridad de un insight sobre <paramref name="games"/>, con su peso en las partidas válidas de la cuenta.</summary>
    internal static int Priority(double effect, IReadOnlyCollection<AccountMatch> games, int accountValidGames, DateTimeOffset now)
    {
        var share = accountValidGames == 0 ? 0 : (double)games.Count / accountValidGames;
        var recency = games.Count == 0 ? 0 : (double)games.Count(g => g.Match.StartedAt >= now - RecencyWindow) / games.Count;
        return (int)Math.Round(100 * ((EffectWeight * Math.Min(effect, 1)) + (ShareWeight * share) + (RecencyWeight * recency)));
    }

    // Orden total: ante igual prioridad, el resultado no depende del orden de las partidas de entrada.
    public static IOrderedEnumerable<Insight> InPriorityOrder(IEnumerable<Insight> insights) => insights
        .OrderByDescending(i => i.Priority)
        .ThenByDescending(i => i.Evidence.Games)
        .ThenBy(i => i.Type)
        .ThenBy(i => i.Segment.Role)
        .ThenBy(i => i.Segment.ChampionClass)
        .ThenBy(i => i.Segment.OpponentClass)
        .ThenBy(i => i.Segment.ChampionId)
        .ThenBy(i => i.Evidence.Metric);

    private static IEnumerable<Insight> LaneInsights(SegmentStats stats, IReadOnlyList<AccountMatch> games, Func<double, int> priority)
    {
        foreach (var metric in MetricCatalog.ForRole(stats.Segment.Role!.Value))
        {
            // R2 también sobre las partidas comparables: sin rival único o sin timeline no cuentan.
            if (LaneComparison.Compare(games, metric) is not { } comparison
                || comparison.Games < stats.RequiredGames
                || comparison.OpponentMean == 0)
            {
                continue;
            }

            var sign = metric.Definition.Direction == MetricDirection.LowerIsBetter ? -1 : 1;
            var advantage = sign * comparison.MeanDiff / Math.Abs(comparison.OpponentMean);
            if (Math.Abs(advantage) < MinRelativeLaneDiff)
            {
                continue;
            }

            InsightType? type = advantage > 0 && comparison.PercentAhead > 0.5 ? InsightType.Fortaleza
                : advantage < 0 && comparison.PercentAhead < 0.5 ? InsightType.Ajuste
                : null;
            if (type is null)
            {
                continue;
            }

            var evidence = new InsightEvidence(comparison.Games, stats.WinRate, metric.Definition.Id,
                comparison.OwnMean, comparison.OpponentMean, comparison.PercentAhead);
            yield return new Insight(stats, type.Value, priority(Math.Abs(advantage) * metric.Weight), evidence);
        }
    }
}
