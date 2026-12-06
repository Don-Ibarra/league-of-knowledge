using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Analysis;

/// <summary>
/// Una métrica comparada entre victorias y derrotas (RF-09). Con <see cref="IsLaneDiff"/> los valores son la diferencia
/// contra el rival de línea (métricas de timeline, §6.3); si no, el valor propio.
/// </summary>
public sealed record WinFactor(RoleMetric Metric, bool IsLaneDiff, int Wins, int Losses, double WinMean, double LossMean, EffectSize Effect)
{
    public bool IsRelevant => Effect.IsRelevant;
}

/// <summary>Factores de victoria de un segmento, ordenados por |d| de mayor a menor (RF-09 CA2).</summary>
public sealed record WinFactorReport(Segment Segment, int Wins, int Losses, int RequiredWins, int RequiredLosses, IReadOnlyList<WinFactor> Factors)
{
    public bool IsSampleSufficient => Wins >= RequiredWins && Losses >= RequiredLosses;
}

/// <summary>Qué separa las victorias de las derrotas del jugador en un segmento: d de Cohen por métrica del rol (RF-09).</summary>
public static class WinFactorAnalyzer
{
    public static WinFactorReport Analyze(Segment segment, IEnumerable<AccountMatch> games, SampleThresholds? thresholds = null)
    {
        if (segment.Role is not { } role)
        {
            throw new DomainValidationException("WinFactor.SinRol", "Los factores de victoria se calculan sobre un segmento con rol.");
        }

        thresholds ??= SampleThresholds.Default;
        var valid = games.Where(g => !g.Match.IsRemake && g.Role is not null).ToList();
        var wins = valid.Where(g => g.Win).ToList();
        var losses = valid.Where(g => !g.Win).ToList();
        var report = new WinFactorReport(segment, wins.Count, losses.Count, thresholds.WinFactorWins, thresholds.WinFactorLosses, []);
        if (!report.IsSampleSufficient)
        {
            return report;
        }

        var factors = MetricCatalog.ForRole(role)
            .Select(metric => Factor(metric, wins, losses, thresholds))
            .OfType<WinFactor>()
            .OrderByDescending(f => Math.Abs(f.Effect.Value))
            .ThenBy(f => f.Metric.Definition.Id)
            .ToList();
        return report with { Factors = factors };
    }

    private static WinFactor? Factor(RoleMetric metric, List<AccountMatch> wins, List<AccountMatch> losses, SampleThresholds thresholds)
    {
        var definition = metric.Definition;
        var laneDiff = definition.RequiresTimeline;
        double? ValueOf(AccountMatch game) => laneDiff
            ? game.LaneOpponent is { } opponent
              && definition.Measure(game.Match, game.Self) is { } own
              && definition.Measure(game.Match, opponent) is { } rival
                ? own.Value - rival.Value
                : null
            : definition.Measure(game.Match, game.Self)?.Value;

        // R2 por métrica: un dato faltante (sin timeline, sin rival único) no se imputa y achica la muestra.
        var winValues = wins.Select(ValueOf).OfType<double>().ToList();
        var lossValues = losses.Select(ValueOf).OfType<double>().ToList();
        if (winValues.Count < thresholds.WinFactorWins || lossValues.Count < thresholds.WinFactorLosses)
        {
            return null;
        }

        return EffectSize.Cohen(winValues, lossValues) is { } effect
            ? new WinFactor(metric, laneDiff, winValues.Count, lossValues.Count, winValues.Average(), lossValues.Average(), effect)
            : null;
    }
}
