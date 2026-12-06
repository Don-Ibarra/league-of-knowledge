using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Insights;

public enum InsightType
{
    Fortaleza,
    Ajuste,
    Pool,
    Matchup,
    Tendencia,
    MuestraInsuficiente,
}

/// <summary>
/// Números que respaldan un insight (RF-12 CA2). Solo datos de la cuenta y agregados del rival de línea:
/// ningún identificador de otro jugador (R4). <see cref="EarlierWinRate"/> y <see cref="RecentWinRate"/> son de una
/// tendencia (RF-10 CA3); <see cref="Strongest"/> y <see cref="Weakest"/>, de un campeón que depende del matchup (RF-11 CA2).
/// </summary>
public sealed record InsightEvidence(
    int Games,
    WinRate? WinRate,
    MetricId? Metric = null,
    double? OwnValue = null,
    double? OpponentValue = null,
    double? PercentAhead = null,
    double? EarlierWinRate = null,
    double? RecentWinRate = null,
    ClassMatchup? Strongest = null,
    ClassMatchup? Weakest = null)
{
    public static InsightEvidence ForSegment(SegmentStats stats) => new(stats.WinRate.Games, stats.WinRate);
}

/// <summary>Conclusión del motor sobre un segmento. R1 y R2 son invariantes: un insight que las viole no se puede construir.</summary>
public sealed class Insight
{
    private static readonly InsightType[] RequireSufficientSample = [InsightType.Fortaleza, InsightType.Ajuste, InsightType.Pool];

    // Solo un ajuste de rol/clase o un campeón débil del pool pueden sugerir jugar menos; nunca una tendencia ni un matchup.
    private static readonly InsightType[] CanSuggestAbandoning = [InsightType.Ajuste, InsightType.Pool];

    public Insight(SegmentStats context, InsightType type, int priority, InsightEvidence evidence, bool suggestsAbandoning = false)
    {
        if (priority is < 0 or > 100)
        {
            throw new DomainValidationException("Insight.Prioridad", "La prioridad va de 0 a 100.");
        }

        if (RequireSufficientSample.Contains(type) && !context.IsSampleSufficient)
        {
            throw new DomainValidationException(
                "Insight.MuestraInsuficiente",
                $"Un insight de tipo {type} necesita muestra suficiente; corresponde MuestraInsuficiente (R2).");
        }

        if (suggestsAbandoning && (!CanSuggestAbandoning.Contains(type) || context is { NetWins: > 0, IsSampleSufficient: true }))
        {
            throw new DomainValidationException(
                "Insight.R1",
                "No se recomienda abandonar un segmento con victorias netas positivas y muestra suficiente (R1).");
        }

        Context = context;
        Type = type;
        Priority = priority;
        Evidence = evidence;
        SuggestsAbandoning = suggestsAbandoning;
    }

    public SegmentStats Context { get; }

    public Segment Segment => Context.Segment;

    public InsightType Type { get; }

    /// <summary>0–100; más alto se muestra primero (R3).</summary>
    public int Priority { get; }

    public InsightEvidence Evidence { get; }

    /// <summary>True si el insight recomienda jugar menos el segmento.</summary>
    public bool SuggestsAbandoning { get; }
}
