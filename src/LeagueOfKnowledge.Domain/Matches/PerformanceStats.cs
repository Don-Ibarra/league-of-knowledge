using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Matches;

/// <summary>
/// Estadísticas de fin de partida de un participante (Match-V5). Los campos que vienen de <c>challenges</c>
/// son nulables: el spike S-02 los encontró en el 100 % de las partidas válidas, pero el catálogo tiene
/// fallbacks calculados con campos base por si alguna vez faltan.
/// </summary>
public sealed record PerformanceStats
{
    public required int Kills { get; init; }
    public required int Deaths { get; init; }
    public required int Assists { get; init; }
    public required int GoldEarned { get; init; }
    public required int TotalMinionsKilled { get; init; }
    public required int NeutralMinionsKilled { get; init; }
    public required int VisionScore { get; init; }
    public required int DamageToChampions { get; init; }
    public required int DamageToObjectives { get; init; }
    public required int DamageToBuildings { get; init; }
    public required int WardsKilled { get; init; }

    /// <summary>Segundos de control de masas aplicados a rivales.</summary>
    public required int TimeCCingOthers { get; init; }
    public required int DragonKills { get; init; }
    public required int BaronKills { get; init; }

    /// <summary><c>challenges.killParticipation</c>, entre 0 y 1.</summary>
    public double? KillParticipation { get; init; }

    /// <summary><c>challenges.teamDamagePercentage</c>, entre 0 y 1.</summary>
    public double? TeamDamagePercentage { get; init; }
    public int? SoloKills { get; init; }
    public int? TurretPlatesTaken { get; init; }
    public int? ControlWardsPlaced { get; init; }

    internal void EnsureValid()
    {
        int?[] counters =
        [
            Kills, Deaths, Assists, GoldEarned, TotalMinionsKilled, NeutralMinionsKilled, VisionScore, DamageToChampions,
            DamageToObjectives, DamageToBuildings, WardsKilled, TimeCCingOthers, DragonKills, BaronKills,
            SoloKills, TurretPlatesTaken, ControlWardsPlaced,
        ];

        if (counters.Any(c => c < 0) || !IsRatio(KillParticipation) || !IsRatio(TeamDamagePercentage))
        {
            throw new DomainValidationException(
                "PerformanceStats.Invalidas",
                "Las estadísticas no pueden ser negativas y las proporciones deben estar entre 0 y 1.");
        }
    }

    private static bool IsRatio(double? value) => value is null or (>= 0 and <= 1);
}

/// <summary>
/// Oro, farmeo (súbditos + monstruos) y experiencia a los minutos 10 y 15, desde la timeline.
/// Nulos si la partida no tiene timeline o no llegó a ese minuto: nunca se imputan con ceros (§6.5).
/// </summary>
public sealed record LaneTimelineStats
{
    public LaneTimelineStats(int? GoldAt10, int? GoldAt15, int? CsAt10, int? CsAt15, int? XpAt10, int? XpAt15)
    {
        if (new[] { GoldAt10, GoldAt15, CsAt10, CsAt15, XpAt10, XpAt15 }.Any(v => v < 0))
        {
            throw new DomainValidationException("LaneTimelineStats.Negativas", "Las estadísticas de timeline no pueden ser negativas.");
        }

        this.GoldAt10 = GoldAt10;
        this.GoldAt15 = GoldAt15;
        this.CsAt10 = CsAt10;
        this.CsAt15 = CsAt15;
        this.XpAt10 = XpAt10;
        this.XpAt15 = XpAt15;
    }

    public int? GoldAt10 { get; init; }
    public int? GoldAt15 { get; init; }
    public int? CsAt10 { get; init; }
    public int? CsAt15 { get; init; }
    public int? XpAt10 { get; init; }
    public int? XpAt15 { get; init; }
}
