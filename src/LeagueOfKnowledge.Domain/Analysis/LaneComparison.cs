using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Analysis;

/// <summary>Valor propio − valor del rival de línea en una misma partida.</summary>
public sealed record LaneDiff(MatchId MatchId, MetricId Metric, double Own, double Opponent)
{
    public double Diff => Own - Opponent;
}

/// <summary>Comparación de una métrica contra el rival de línea en un conjunto de partidas (RF-08 CA2).</summary>
public sealed record LaneComparisonResult(
    RoleMetric Metric,
    int Games,
    double MeanDiff,
    double MedianDiff,
    double PercentAhead,
    double OwnMean,
    double OpponentMean);

public static class LaneComparison
{
    /// <summary>
    /// Solo participan las partidas con rival de línea único y con la métrica presente en ambos:
    /// un dato faltante (ej. sin timeline) saca a la partida de la comparación, no se imputa con cero.
    /// </summary>
    public static IReadOnlyList<LaneDiff> Diffs(IEnumerable<AccountMatch> games, MetricDefinition metric) =>
        games
            .Where(g => !g.Match.IsRemake && g.LaneOpponent is not null)
            .Select(g => (g.Match, Own: metric.Measure(g.Match, g.Self), Opponent: metric.Measure(g.Match, g.LaneOpponent!)))
            .Where(x => x.Own is not null && x.Opponent is not null)
            .Select(x => new LaneDiff(x.Match.Id, metric.Id, x.Own!.Value, x.Opponent!.Value))
            .ToList();

    /// <summary>
    /// "Superar al rival" depende del sentido de la métrica: en <see cref="MetricDirection.LowerIsBetter"/>
    /// (ej. muertes) es tener menos. Un empate no cuenta como superarlo.
    /// </summary>
    public static LaneComparisonResult? Compare(IEnumerable<AccountMatch> games, RoleMetric metric)
    {
        var diffs = Diffs(games, metric.Definition);
        if (diffs.Count == 0)
        {
            return null;
        }

        var lowerIsBetter = metric.Definition.Direction == MetricDirection.LowerIsBetter;
        var ahead = diffs.Count(d => lowerIsBetter ? d.Diff < 0 : d.Diff > 0);

        return new LaneComparisonResult(
            metric,
            diffs.Count,
            MeanDiff: diffs.Average(d => d.Diff),
            MedianDiff: Median(diffs.Select(d => d.Diff)),
            PercentAhead: (double)ahead / diffs.Count,
            OwnMean: diffs.Average(d => d.Own),
            OpponentMean: diffs.Average(d => d.Opponent));
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
