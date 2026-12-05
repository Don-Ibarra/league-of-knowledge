using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Analysis;

/// <summary>Métricas del catálogo (§6.3). Las de timeline (<c>…At10</c>, <c>…At15</c>) se comparan contra el rival de línea.</summary>
public enum MetricId
{
    KillParticipation,
    DeathsPerMin,
    DamageShare,
    GoldPerMin,
    VisionPerMin,
    GoldAt15,
    CsAt10,
    XpAt15,
    SoloKills,
    TurretPlatesTaken,
    DamageToBuildings,
    JungleCsPerMin,
    ObjectiveDamage,
    EpicMonsterKills,
    ControlWardsPlaced,
    CsPerMin,
    DamagePerMin,
    DamagePerGold,
    WardsKilled,
    CcTimePerMin,
    AssistsPerMin,
}

public sealed record MetricValue
{
    public MetricValue(MetricId Metric, double Value)
    {
        if (!double.IsFinite(Value))
        {
            throw new DomainValidationException("MetricValue.NoFinito", $"El valor de {Metric} debe ser un número finito.");
        }

        this.Metric = Metric;
        this.Value = Value;
    }

    public MetricId Metric { get; }

    public double Value { get; }
}
