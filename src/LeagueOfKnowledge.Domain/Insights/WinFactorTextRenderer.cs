using LeagueOfKnowledge.Domain.Analysis;

namespace LeagueOfKnowledge.Domain.Insights;

/// <summary>Texto de los factores de victoria (RF-09 CA3), con plantillas y solo con números del análisis.</summary>
public static class WinFactorTextRenderer
{
    public static string Render(WinFactorReport report)
    {
        var segment = InsightTextRenderer.Describe(report.Segment);
        if (!report.IsSampleSufficient)
        {
            return $"{InsightTextRenderer.Capitalize(segment)} tenés {Count(report.Wins, "victoria", "victorias")} y " +
                $"{Count(report.Losses, "derrota", "derrotas")}: hacen falta al menos {report.RequiredWins} de cada una para ver qué las separa.";
        }

        var relevant = report.Factors.Where(f => f.IsRelevant).ToList();
        if (relevant.Count == 0)
        {
            return $"{InsightTextRenderer.Capitalize(segment)} ninguna métrica separa con claridad tus victorias de tus derrotas: " +
                $"ninguna llega a un tamaño de efecto de {EffectSize.RelevanceThreshold.ToString("0.0", InsightTextRenderer.EsAr)}.";
        }

        var top = relevant[0];
        var metric = top.Metric.Definition;
        var text = top.IsLaneDiff
            ? $"{InsightTextRenderer.Capitalize(segment)}, cuando ganás sacás {InsightTextRenderer.SignedValue(metric.Id, top.WinMean)} " +
              $"de {metric.DisplayName} sobre tu rival; cuando perdés, {InsightTextRenderer.SignedValue(metric.Id, top.LossMean)}."
            : $"{InsightTextRenderer.Capitalize(segment)}, cuando ganás promediás {InsightTextRenderer.Value(metric.Id, top.WinMean)} " +
              $"de {metric.DisplayName}; cuando perdés, {InsightTextRenderer.Value(metric.Id, top.LossMean)}.";
        text += " Es lo que más separa tus victorias de tus derrotas.";

        if (relevant.Count > 1)
        {
            var others = relevant.Skip(1).Select(f => f.Metric.Definition.DisplayName).ToList();
            text += $" También {(others.Count == 1 ? "pesa" : "pesan")} {InsightTextRenderer.JoinList(others)}.";
        }

        return text;
    }

    private static string Count(int value, string singular, string plural) => $"{value} {(value == 1 ? singular : plural)}";
}
