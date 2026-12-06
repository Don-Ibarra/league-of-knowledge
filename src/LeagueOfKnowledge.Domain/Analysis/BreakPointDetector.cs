using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Analysis;

/// <summary>Parámetros de RF-13 CA2 y CA3. Las pendientes son victorias netas por partida, entre −1 y +1.</summary>
public sealed record BreakPointSettings
{
    public static BreakPointSettings Default { get; } = new();

    /// <summary>Partidas de la ventana móvil con que se mide la pendiente antes y después de cada partida.</summary>
    public int Window { get; init; } = 20;

    /// <summary>Cambio de pendiente que alcanza por sí solo (de −0,3 a +0,3, por ejemplo).</summary>
    public double MagnitudeThreshold { get; init; } = 0.6;

    /// <summary>Cambio mínimo cuando además la pendiente cambia de signo.</summary>
    public double SignChangeThreshold { get; init; } = 0.3;

    /// <summary>Separación mínima entre dos puntos, para que una racha no ocupe todos los cupos.</summary>
    public int MinDistance { get; init; } = 25;

    public int MaxPoints { get; init; } = 3;

    /// <summary>Partidas que se comparan antes y después de cada punto (CA3). También es el mínimo de cada lado.</summary>
    public int ComparisonSpan { get; init; } = 30;

    internal void EnsureValid()
    {
        if (Window < 1 || MinDistance < 1 || MaxPoints < 1 || ComparisonSpan < Window
            || MagnitudeThreshold <= 0 || SignChangeThreshold <= 0)
        {
            throw new DomainValidationException(
                "BreakPointSettings.Invalidos",
                "La ventana, la distancia mínima y el máximo de puntos deben ser positivos, los umbrales mayores que cero y la comparación al menos tan larga como la ventana.");
        }
    }
}

/// <summary>Cambio de participación de un rol o una clase entre las partidas previas y las posteriores (0 a 1).</summary>
public sealed record ShareChange<T>(T Key, double Before, double After)
{
    public double Delta => After - Before;
}

public sealed record ChampionChange(int ChampionId, int GamesBefore, int GamesAfter);

/// <summary>Promedio de una métrica común antes y después.</summary>
public sealed record MetricChange(MetricId Metric, double Before, double After);

/// <summary>Las <see cref="BreakPointSettings.ComparisonSpan"/> partidas previas contra las posteriores (RF-13 CA3).</summary>
public sealed record BreakPointComparison(
    int GamesBefore,
    int GamesAfter,
    double NetPerGameBefore,
    double NetPerGameAfter,
    IReadOnlyList<ShareChange<Role>> Roles,
    IReadOnlyList<ShareChange<ChampionClass>> Classes,
    IReadOnlyList<ChampionChange> ChampionsStarted,
    IReadOnlyList<ChampionChange> ChampionsDropped,
    IReadOnlyList<MetricChange> Metrics);

/// <summary>
/// Partida desde la que cambia la pendiente de la curva. <see cref="GameIndex"/> es su posición entre las partidas
/// válidas ordenadas por fecha; <see cref="SlopeBefore"/> y <see cref="SlopeAfter"/> usan la ventana móvil.
/// </summary>
public sealed record BreakPoint(
    int GameIndex,
    MatchId MatchId,
    DateTimeOffset StartedAt,
    double SlopeBefore,
    double SlopeAfter,
    BreakPointComparison Comparison)
{
    public double SlopeChange => SlopeAfter - SlopeBefore;
}

/// <summary>
/// Puntos de quiebre de la curva de victorias netas (RF-13 CA2 y CA3). Describe qué cambió alrededor de cada punto;
/// nunca afirma por qué cambió la curva (CA4).
/// </summary>
public static class BreakPointDetector
{
    /// <summary>Cambio de participación de un rol o clase que vale la pena contar (20 puntos porcentuales).</summary>
    public const double ShareChangeThreshold = 0.2;

    /// <summary>Partidas para que un campeón cuente como nuevo o abandonado en un lado de la comparación.</summary>
    public const int ChampionMinGames = 3;

    /// <summary>Cambio relativo de una métrica que vale la pena contar.</summary>
    public const double MetricChangeThreshold = 0.15;

    private const int MaxMetrics = 2;

    private static readonly MetricId[] KeyMetrics =
        [MetricId.KillParticipation, MetricId.DeathsPerMin, MetricId.DamageShare, MetricId.GoldPerMin, MetricId.VisionPerMin];

    public static IReadOnlyList<BreakPoint> Detect(
        IEnumerable<AccountMatch> games,
        Func<int, Role, ChampionClass?> championClassOf,
        BreakPointSettings? settings = null)
    {
        settings ??= BreakPointSettings.Default;
        settings.EnsureValid();

        // Las mismas partidas que la curva de victorias netas: sin remakes y con rol.
        var valid = games
            .Where(g => !g.Match.IsRemake && g.Role is not null)
            .OrderBy(g => g.Match.StartedAt)
            .ToList();
        var span = settings.ComparisonSpan;
        if (valid.Count < 2 * span)
        {
            return [];
        }

        // prefix[i] = victorias netas de las primeras i partidas.
        var prefix = new int[valid.Count + 1];
        for (var i = 0; i < valid.Count; i++)
        {
            prefix[i + 1] = prefix[i] + (valid[i].Win ? 1 : -1);
        }

        double Slope(int from, int count) => (double)(prefix[from + count] - prefix[from]) / count;

        var candidates = new List<(int Index, double Before, double After)>();
        for (var index = span; index <= valid.Count - span; index++)
        {
            var before = Slope(index - settings.Window, settings.Window);
            var after = Slope(index, settings.Window);
            var change = Math.Abs(after - before);
            var signFlip = before * after < 0;
            if (change >= settings.MagnitudeThreshold || (signFlip && change >= settings.SignChangeThreshold))
            {
                candidates.Add((index, before, after));
            }
        }

        // El cambio más fuerte primero; a igual cambio, el más antiguo. Se descarta lo que cae cerca de uno elegido.
        var chosen = new List<(int Index, double Before, double After)>();
        foreach (var candidate in candidates.OrderByDescending(c => Math.Abs(c.After - c.Before)).ThenBy(c => c.Index))
        {
            if (chosen.Count == settings.MaxPoints)
            {
                break;
            }

            if (chosen.All(c => Math.Abs(c.Index - candidate.Index) >= settings.MinDistance))
            {
                chosen.Add(candidate);
            }
        }

        return chosen
            .OrderBy(c => c.Index)
            .Select(c => new BreakPoint(
                c.Index,
                valid[c.Index].Match.Id,
                valid[c.Index].Match.StartedAt,
                c.Before,
                c.After,
                Compare(valid.GetRange(c.Index - span, span), valid.GetRange(c.Index, span), championClassOf)))
            .ToList();
    }

    private static BreakPointComparison Compare(
        IReadOnlyList<AccountMatch> before, IReadOnlyList<AccountMatch> after, Func<int, Role, ChampionClass?> championClassOf)
    {
        static double NetPerGame(IReadOnlyList<AccountMatch> games) => (double)games.Sum(g => g.Win ? 1 : -1) / games.Count;

        var roles = Shares(before, after, g => g.Role)
            .Select(s => new ShareChange<Role>(s.Key!.Value, s.Before, s.After))
            .ToList();
        var classes = Shares(before, after, g => championClassOf(g.Self.ChampionId, g.Role!.Value))
            .Select(s => new ShareChange<ChampionClass>(s.Key!.Value, s.Before, s.After))
            .ToList();

        var championsBefore = before.CountBy(g => g.Self.ChampionId).ToDictionary();
        var championsAfter = after.CountBy(g => g.Self.ChampionId).ToDictionary();
        var started = championsAfter
            .Where(c => c.Value >= ChampionMinGames && championsBefore.GetValueOrDefault(c.Key) <= 1)
            .Select(c => new ChampionChange(c.Key, championsBefore.GetValueOrDefault(c.Key), c.Value))
            .OrderByDescending(c => c.GamesAfter).ThenBy(c => c.ChampionId)
            .ToList();
        var dropped = championsBefore
            .Where(c => c.Value >= ChampionMinGames && championsAfter.GetValueOrDefault(c.Key) <= 1)
            .Select(c => new ChampionChange(c.Key, c.Value, championsAfter.GetValueOrDefault(c.Key)))
            .OrderByDescending(c => c.GamesBefore).ThenBy(c => c.ChampionId)
            .ToList();

        return new BreakPointComparison(
            before.Count,
            after.Count,
            NetPerGame(before),
            NetPerGame(after),
            roles,
            classes,
            started,
            dropped,
            MetricChanges(before, after));
    }

    // Solo los roles o clases cuya participación cambió al menos ShareChangeThreshold, de mayor a menor cambio.
    private static List<ShareChange<TKey?>> Shares<TKey>(
        IReadOnlyList<AccountMatch> before, IReadOnlyList<AccountMatch> after, Func<AccountMatch, TKey?> keyOf)
        where TKey : struct
    {
        var keys = before.Concat(after).Select(keyOf).OfType<TKey>().Distinct();
        return keys
            .Select(key => new ShareChange<TKey?>(
                key,
                (double)before.Count(g => Equals(keyOf(g), key)) / before.Count,
                (double)after.Count(g => Equals(keyOf(g), key)) / after.Count))
            .Where(s => Math.Abs(s.Delta) >= ShareChangeThreshold)
            .OrderByDescending(s => Math.Abs(s.Delta))
            .ToList();
    }

    private static List<MetricChange> MetricChanges(IReadOnlyList<AccountMatch> before, IReadOnlyList<AccountMatch> after)
    {
        double? Average(IReadOnlyList<AccountMatch> games, MetricDefinition metric)
        {
            var values = games.Select(g => metric.Measure(g.Match, g.Self)?.Value).OfType<double>().ToList();
            return values.Count == 0 ? null : values.Average();
        }

        return KeyMetrics
            .Select(MetricCatalog.Get)
            .Select(metric => (metric.Id, Before: Average(before, metric), After: Average(after, metric)))
            .Where(m => m.Before is > 0 && m.After is not null
                && Math.Abs(m.After.Value - m.Before.Value) / m.Before.Value >= MetricChangeThreshold)
            .OrderByDescending(m => Math.Abs(m.After!.Value - m.Before!.Value) / m.Before.Value)
            .Take(MaxMetrics)
            .Select(m => new MetricChange(m.Id, m.Before!.Value, m.After!.Value))
            .ToList();
    }
}
