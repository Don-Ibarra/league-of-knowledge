using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Analysis;

public enum MetricDirection
{
    HigherIsBetter,
    LowerIsBetter,
}

public enum MetricUnit
{
    /// <summary>Conteo, valor por minuto u oro.</summary>
    Number,

    /// <summary>Proporción entre 0 y 1; se muestra como porcentaje.</summary>
    Ratio,
}

/// <summary>Una métrica del catálogo: qué mide, en qué sentido es mejor y cómo se calcula para un participante.</summary>
public sealed class MetricDefinition
{
    private readonly Func<Match, ParticipantPerformance, double?> _extract;

    internal MetricDefinition(
        MetricId id,
        string displayName,
        MetricDirection direction,
        MetricUnit unit,
        bool requiresTimeline,
        Func<Match, ParticipantPerformance, double?> extract)
    {
        Id = id;
        DisplayName = displayName;
        Direction = direction;
        Unit = unit;
        RequiresTimeline = requiresTimeline;
        _extract = extract;
    }

    public MetricId Id { get; }

    /// <summary>Nombre para el usuario, en español rioplatense.</summary>
    public string DisplayName { get; }

    public MetricDirection Direction { get; }

    public MetricUnit Unit { get; }

    public bool RequiresTimeline { get; }

    /// <summary>Null cuando el dato no existe (sin timeline, partida corta, división por cero): nunca se imputa.</summary>
    public MetricValue? Measure(Match match, ParticipantPerformance participant) =>
        _extract(match, participant) is { } value && double.IsFinite(value) ? new MetricValue(Id, value) : null;
}

/// <summary>Métrica aplicada a un rol, con su peso (las de "peso doble" de §6.3 valen 2).</summary>
public sealed record RoleMetric(MetricDefinition Definition, int Weight);

/// <summary>
/// Catálogo de métricas por rol (§6.3), declarado como datos y no como <c>if</c> dispersos.
/// Las métricas de timeline miden el valor propio; el <c>LaneDiff</c> contra el rival lo calcula <c>LaneComparison</c>.
/// </summary>
public static class MetricCatalog
{
    private static readonly Dictionary<MetricId, MetricDefinition> Definitions = new MetricDefinition[]
    {
        new(MetricId.KillParticipation, "participación en kills", MetricDirection.HigherIsBetter, MetricUnit.Ratio, false,
            (m, p) => p.Stats.KillParticipation ?? Ratio(p.Stats.Kills + p.Stats.Assists, TeamSum(m, p, s => s.Kills))),
        new(MetricId.DeathsPerMin, "muertes por minuto", MetricDirection.LowerIsBetter, MetricUnit.Number, false,
            (m, p) => PerMinute(m, p.Stats.Deaths)),
        new(MetricId.DamageShare, "porcentaje del daño del equipo", MetricDirection.HigherIsBetter, MetricUnit.Ratio, false,
            (m, p) => p.Stats.TeamDamagePercentage ?? Ratio(p.Stats.DamageToChampions, TeamSum(m, p, s => s.DamageToChampions))),
        new(MetricId.GoldPerMin, "oro por minuto", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (m, p) => PerMinute(m, p.Stats.GoldEarned)),
        new(MetricId.VisionPerMin, "visión por minuto", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (m, p) => PerMinute(m, p.Stats.VisionScore)),
        new(MetricId.GoldAt15, "oro al minuto 15", MetricDirection.HigherIsBetter, MetricUnit.Number, true,
            (_, p) => p.Timeline?.GoldAt15),
        new(MetricId.CsAt10, "farmeo al minuto 10", MetricDirection.HigherIsBetter, MetricUnit.Number, true,
            (_, p) => p.Timeline?.CsAt10),
        new(MetricId.XpAt15, "experiencia al minuto 15", MetricDirection.HigherIsBetter, MetricUnit.Number, true,
            (_, p) => p.Timeline?.XpAt15),
        new(MetricId.SoloKills, "kills en solitario", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (_, p) => p.Stats.SoloKills),
        new(MetricId.TurretPlatesTaken, "placas de torre", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (_, p) => p.Stats.TurretPlatesTaken),
        new(MetricId.DamageToBuildings, "daño a estructuras", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (_, p) => p.Stats.DamageToBuildings),
        new(MetricId.JungleCsPerMin, "farmeo de jungla por minuto", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (m, p) => PerMinute(m, p.Stats.NeutralMinionsKilled)),
        new(MetricId.ObjectiveDamage, "daño a objetivos", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (_, p) => p.Stats.DamageToObjectives),
        new(MetricId.EpicMonsterKills, "dragones y barones asegurados", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (_, p) => p.Stats.DragonKills + p.Stats.BaronKills),
        new(MetricId.ControlWardsPlaced, "guardianes de control colocados", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (_, p) => p.Stats.ControlWardsPlaced),
        new(MetricId.CsPerMin, "farmeo por minuto", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (m, p) => PerMinute(m, p.Stats.TotalMinionsKilled + p.Stats.NeutralMinionsKilled)),
        new(MetricId.DamagePerMin, "daño a campeones por minuto", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (m, p) => PerMinute(m, p.Stats.DamageToChampions)),
        new(MetricId.DamagePerGold, "daño por cada punto de oro", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (_, p) => Ratio(p.Stats.DamageToChampions, p.Stats.GoldEarned)),
        new(MetricId.WardsKilled, "guardianes destruidos", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (_, p) => p.Stats.WardsKilled),
        new(MetricId.CcTimePerMin, "control de masas por minuto", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (m, p) => PerMinute(m, p.Stats.TimeCCingOthers)),
        new(MetricId.AssistsPerMin, "asistencias por minuto", MetricDirection.HigherIsBetter, MetricUnit.Number, false,
            (m, p) => PerMinute(m, p.Stats.Assists)),
    }.ToDictionary(d => d.Id);

    private static readonly MetricId[] Common =
        [MetricId.KillParticipation, MetricId.DeathsPerMin, MetricId.DamageShare, MetricId.GoldPerMin, MetricId.VisionPerMin, MetricId.GoldAt15];

    private static readonly Dictionary<Role, (MetricId Id, int Weight)[]> Specific = new()
    {
        [Role.Top] = [(MetricId.CsAt10, 1), (MetricId.XpAt15, 1), (MetricId.SoloKills, 1), (MetricId.TurretPlatesTaken, 1), (MetricId.DamageToBuildings, 1)],
        [Role.Jungle] = [(MetricId.JungleCsPerMin, 1), (MetricId.ObjectiveDamage, 1), (MetricId.EpicMonsterKills, 1), (MetricId.ControlWardsPlaced, 1), (MetricId.XpAt15, 1)],
        [Role.Mid] = [(MetricId.CsAt10, 1), (MetricId.CsPerMin, 1), (MetricId.SoloKills, 1), (MetricId.DamagePerMin, 1)],
        [Role.Bottom] = [(MetricId.CsPerMin, 1), (MetricId.CsAt10, 1), (MetricId.DamagePerGold, 1), (MetricId.DamageShare, 2)],
        [Role.Support] = [(MetricId.VisionPerMin, 2), (MetricId.ControlWardsPlaced, 1), (MetricId.WardsKilled, 1), (MetricId.CcTimePerMin, 1), (MetricId.AssistsPerMin, 1)],
    };

    private static readonly Dictionary<Role, IReadOnlyList<RoleMetric>> ByRole = Enum.GetValues<Role>().ToDictionary(
        role => role,
        role => (IReadOnlyList<RoleMetric>)Common.Select(id => (Id: id, Weight: 1))
            .Concat(Specific[role])
            .GroupBy(m => m.Id)
            .Select(g => new RoleMetric(Definitions[g.Key], g.Max(m => m.Weight)))
            .ToList());

    public static IReadOnlyCollection<MetricDefinition> All => Definitions.Values;

    public static MetricDefinition Get(MetricId id) => Definitions[id];

    public static IReadOnlyList<RoleMetric> ForRole(Role role) => ByRole[role];

    private static double? PerMinute(Match match, int value) => value / match.Duration.TotalMinutes;

    private static double? Ratio(double numerator, double denominator) => denominator == 0 ? null : numerator / denominator;

    private static int TeamSum(Match match, ParticipantPerformance participant, Func<PerformanceStats, int> selector) =>
        match.Participants.Where(p => p.Team == participant.Team).Sum(p => selector(p.Stats));
}
