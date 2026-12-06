using System.Globalization;
using LeagueOfKnowledge.Domain.Analysis;

namespace LeagueOfKnowledge.Domain.Insights;

/// <summary>
/// Explicación de un punto de quiebre en español rioplatense (RF-13 CA3). Solo describe qué cambió al mismo tiempo
/// que la curva: "coincide con", nunca "porque" (CA4).
/// </summary>
public static class BreakPointTextRenderer
{
    private static readonly CultureInfo EsAr = CultureInfo.GetCultureInfo("es-AR");

    /// <param name="championName">Nombre visible de un campeón, o null si no está en el catálogo.</param>
    public static string Render(BreakPoint point, Func<int, string?> championName)
    {
        var comparison = point.Comparison;
        var opening =
            $"Desde el {point.StartedAt.ToString("dd/MM", EsAr)} tu curva pasó de {Slope(comparison.NetPerGameBefore)} " +
            $"a {Slope(comparison.NetPerGameAfter)} victorias netas por partida " +
            $"({comparison.GamesBefore} partidas antes y {comparison.GamesAfter} después).";

        var changes = new List<string>();
        changes.AddRange(comparison.Roles.Select(r =>
            $"pasaste de {InsightTextRenderer.Percent(r.Before)} a {InsightTextRenderer.Percent(r.After)} de partidas de {InsightTextRenderer.RoleName(r.Key)}"));
        changes.AddRange(comparison.Classes.Select(c =>
            $"jugaste {(c.Delta > 0 ? "más" : "menos")} {InsightTextRenderer.ClassName(c.Key)} " +
            $"({InsightTextRenderer.Percent(c.Before)} → {InsightTextRenderer.Percent(c.After)})"));
        if (Names(comparison.ChampionsStarted, championName) is { } started)
        {
            changes.Add($"empezaste a jugar {started}");
        }

        if (Names(comparison.ChampionsDropped, championName) is { } dropped)
        {
            changes.Add($"dejaste de jugar {dropped}");
        }

        changes.AddRange(comparison.Metrics.Select(m =>
            $"tu {MetricCatalog.Get(m.Metric).DisplayName} pasó de {InsightTextRenderer.Value(m.Metric, m.Before)} " +
            $"a {InsightTextRenderer.Value(m.Metric, m.After)}"));

        return changes.Count == 0
            ? $"{opening} No coincide con cambios claros de rol, clase ni campeones."
            : $"{opening} Ese cambio coincide con que {Join(changes)}.";
    }

    /// <summary>Victorias netas por partida con un decimal y signo: "−0,2", "+0,4", "0".</summary>
    public static string Slope(double value)
    {
        var rounded = Math.Round(value, 1, MidpointRounding.AwayFromZero);
        var text = Math.Abs(rounded).ToString("0.#", EsAr);
        return rounded switch
        {
            > 0 => $"+{text}",
            < 0 => $"−{text}",
            _ => "0",
        };
    }

    // Los campeones que no están en el catálogo se omiten: mejor no nombrarlos que mostrar un id.
    private static string? Names(IEnumerable<ChampionChange> champions, Func<int, string?> championName)
    {
        var names = champions.Select(c => championName(c.ChampionId)).OfType<string>().ToList();
        return names.Count == 0 ? null : Join(names);
    }

    private static string Join(IReadOnlyList<string> parts) =>
        parts.Count == 1 ? parts[0] : $"{string.Join(", ", parts.Take(parts.Count - 1))} y {parts[^1]}";
}
