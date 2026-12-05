namespace LeagueOfKnowledge.Domain.Analysis;

public enum EffectMagnitude
{
    Negligible,
    Small,
    Medium,
    Large,
}

/// <summary>d de Cohen: diferencia de medias en unidades de desvío combinado (umbrales 0,2 / 0,5 / 0,8).</summary>
public sealed record EffectSize(double Value)
{
    /// <summary>RF-09 CA2: una métrica es relevante como factor de victoria desde |d| ≥ 0,5.</summary>
    public const double RelevanceThreshold = 0.5;

    public EffectMagnitude Magnitude => Math.Abs(Value) switch
    {
        >= 0.8 => EffectMagnitude.Large,
        >= 0.5 => EffectMagnitude.Medium,
        >= 0.2 => EffectMagnitude.Small,
        _ => EffectMagnitude.Negligible,
    };

    public bool IsRelevant => Math.Abs(Value) >= RelevanceThreshold;

    /// <summary>
    /// d = (media(a) − media(b)) / desvío combinado. Devuelve null si algún grupo tiene menos de 2 valores
    /// o si no hay varianza: en esos casos el efecto no está definido y no debe inventarse.
    /// </summary>
    public static EffectSize? Cohen(IReadOnlyList<double> a, IReadOnlyList<double> b)
    {
        if (a.Count < 2 || b.Count < 2)
        {
            return null;
        }

        var meanA = a.Average();
        var meanB = b.Average();
        var varianceA = a.Sum(x => (x - meanA) * (x - meanA)) / (a.Count - 1);
        var varianceB = b.Sum(x => (x - meanB) * (x - meanB)) / (b.Count - 1);
        var pooled = Math.Sqrt(((a.Count - 1) * varianceA + (b.Count - 1) * varianceB) / (a.Count + b.Count - 2));

        return pooled == 0 ? null : new EffectSize((meanA - meanB) / pooled);
    }
}
