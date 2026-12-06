namespace LeagueOfKnowledge.Infrastructure.Persistence.Records;

/// <summary>
/// Fila de <c>matches</c>. <see cref="Domain.Matches.Match"/> es inmutable y se crea con <c>Match.Create</c>,
/// así que se persiste con este registro plano y se rehidrata validando otra vez sus invariantes.
/// No tiene navegación hacia <see cref="RawMatchPayload"/> (ADR-008).
/// </summary>
public sealed class MatchRecord
{
    public required string MatchId { get; init; }
    public int Queue { get; init; }
    public int PatchMajor { get; init; }
    public int PatchMinor { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public int DurationSeconds { get; init; }
    public bool IsRemake { get; init; }
    public bool HasTimeline { get; init; }
    public List<ParticipantRecord> Participants { get; init; } = [];
}

/// <summary>Fila de <c>participants</c>: métricas en columnas para consultar (§10.3), timeline en columnas nulables.</summary>
public sealed class ParticipantRecord
{
    public required string MatchId { get; init; }
    public int ParticipantId { get; init; }

    /// <summary>SHA-256 del PUUID: el de terceros nunca se guarda en claro (ADR-008).</summary>
    public required string PuuidHash { get; init; }
    public int Team { get; init; }
    public string? Role { get; init; }
    public int ChampionId { get; init; }
    public bool Win { get; init; }

    public int Kills { get; init; }
    public int Deaths { get; init; }
    public int Assists { get; init; }
    public int GoldEarned { get; init; }
    public int TotalMinionsKilled { get; init; }
    public int NeutralMinionsKilled { get; init; }
    public int VisionScore { get; init; }
    public int DamageToChampions { get; init; }
    public int DamageToObjectives { get; init; }
    public int DamageToBuildings { get; init; }
    public int WardsKilled { get; init; }
    public int TimeCCingOthers { get; init; }
    public int DragonKills { get; init; }
    public int BaronKills { get; init; }
    public double? KillParticipation { get; init; }
    public double? TeamDamagePercentage { get; init; }
    public int? SoloKills { get; init; }
    public int? TurretPlatesTaken { get; init; }
    public int? ControlWardsPlaced { get; init; }

    public int? GoldAt10 { get; init; }
    public int? GoldAt15 { get; init; }
    public int? CsAt10 { get; init; }
    public int? CsAt15 { get; init; }
    public int? XpAt10 { get; init; }
    public int? XpAt15 { get; init; }
}

/// <summary>JSON crudo de Match-V5 y Timeline-V5 en <c>jsonb</c>, para recalcular métricas sin volver a pedir a Riot (ADR-008).</summary>
public sealed class RawMatchPayload
{
    public required string MatchId { get; init; }
    public required string MatchJson { get; init; }
    public string? TimelineJson { get; init; }
    public DateTimeOffset DownloadedAt { get; init; }
}
