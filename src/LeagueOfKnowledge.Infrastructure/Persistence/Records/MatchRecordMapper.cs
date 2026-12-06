using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Infrastructure.Persistence.Records;

internal static class MatchRecordMapper
{
    public static MatchRecord ToRecord(Match match) => new()
    {
        MatchId = match.Id.Value,
        Queue = (int)match.Queue,
        PatchMajor = match.Patch.Major,
        PatchMinor = match.Patch.Minor,
        StartedAt = match.StartedAt,
        DurationSeconds = (int)match.Duration.TotalSeconds,
        IsRemake = match.IsRemake,
        HasTimeline = match.HasTimeline,
        Participants = match.Participants.Select(p => ToRecord(match.Id, p)).ToList(),
    };

    /// <summary>
    /// Vuelve a pasar por <see cref="Match.Create"/>: una fila corrupta falla acá y no en medio del análisis.
    /// <c>IsRemake</c> se guarda ya calculado y se usa como rendición temprana, que da el mismo resultado.
    /// </summary>
    public static Match ToDomain(MatchRecord record) => Match.Create(
        new MatchId(record.MatchId),
        (Queue)record.Queue,
        new PatchVersion(record.PatchMajor, record.PatchMinor),
        record.StartedAt,
        TimeSpan.FromSeconds(record.DurationSeconds),
        endedInEarlySurrender: record.IsRemake,
        record.HasTimeline,
        record.Participants.Select(p => ToDomain(p, record.HasTimeline)));

    private static ParticipantRecord ToRecord(MatchId matchId, ParticipantPerformance participant)
    {
        var stats = participant.Stats;
        var timeline = participant.Timeline;
        return new ParticipantRecord
        {
            MatchId = matchId.Value,
            ParticipantId = participant.ParticipantId,
            PuuidHash = participant.PuuidHash.Value,
            Team = (int)participant.Team,
            Role = participant.Role?.ToString(),
            ChampionId = participant.ChampionId,
            Win = participant.Win,
            Kills = stats.Kills,
            Deaths = stats.Deaths,
            Assists = stats.Assists,
            GoldEarned = stats.GoldEarned,
            TotalMinionsKilled = stats.TotalMinionsKilled,
            NeutralMinionsKilled = stats.NeutralMinionsKilled,
            VisionScore = stats.VisionScore,
            DamageToChampions = stats.DamageToChampions,
            DamageToObjectives = stats.DamageToObjectives,
            DamageToBuildings = stats.DamageToBuildings,
            WardsKilled = stats.WardsKilled,
            TimeCCingOthers = stats.TimeCCingOthers,
            DragonKills = stats.DragonKills,
            BaronKills = stats.BaronKills,
            KillParticipation = stats.KillParticipation,
            TeamDamagePercentage = stats.TeamDamagePercentage,
            SoloKills = stats.SoloKills,
            TurretPlatesTaken = stats.TurretPlatesTaken,
            ControlWardsPlaced = stats.ControlWardsPlaced,
            GoldAt10 = timeline?.GoldAt10,
            GoldAt15 = timeline?.GoldAt15,
            CsAt10 = timeline?.CsAt10,
            CsAt15 = timeline?.CsAt15,
            XpAt10 = timeline?.XpAt10,
            XpAt15 = timeline?.XpAt15,
        };
    }

    private static ParticipantPerformance ToDomain(ParticipantRecord record, bool hasTimeline) => new(
        record.ParticipantId,
        new PuuidHash(record.PuuidHash),
        (TeamSide)record.Team,
        record.Role is null ? null : Enum.Parse<Role>(record.Role),
        record.ChampionId,
        record.Win,
        new PerformanceStats
        {
            Kills = record.Kills,
            Deaths = record.Deaths,
            Assists = record.Assists,
            GoldEarned = record.GoldEarned,
            TotalMinionsKilled = record.TotalMinionsKilled,
            NeutralMinionsKilled = record.NeutralMinionsKilled,
            VisionScore = record.VisionScore,
            DamageToChampions = record.DamageToChampions,
            DamageToObjectives = record.DamageToObjectives,
            DamageToBuildings = record.DamageToBuildings,
            WardsKilled = record.WardsKilled,
            TimeCCingOthers = record.TimeCCingOthers,
            DragonKills = record.DragonKills,
            BaronKills = record.BaronKills,
            KillParticipation = record.KillParticipation,
            TeamDamagePercentage = record.TeamDamagePercentage,
            SoloKills = record.SoloKills,
            TurretPlatesTaken = record.TurretPlatesTaken,
            ControlWardsPlaced = record.ControlWardsPlaced,
        },
        hasTimeline
            ? new LaneTimelineStats(record.GoldAt10, record.GoldAt15, record.CsAt10, record.CsAt15, record.XpAt10, record.XpAt15)
            : null);
}
