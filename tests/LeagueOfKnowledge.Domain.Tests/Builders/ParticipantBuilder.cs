using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Tests.Builders;

public sealed class ParticipantBuilder
{
    public static readonly PerformanceStats StatsPorDefecto = new()
    {
        Kills = 5,
        Deaths = 4,
        Assists = 7,
        GoldEarned = 11000,
        TotalMinionsKilled = 180,
        NeutralMinionsKilled = 10,
        VisionScore = 25,
        DamageToChampions = 18000,
        DamageToObjectives = 6000,
        DamageToBuildings = 2500,
        WardsKilled = 3,
        TimeCCingOthers = 15,
        DragonKills = 0,
        BaronKills = 0,
        KillParticipation = 0.5,
        TeamDamagePercentage = 0.2,
        SoloKills = 1,
        TurretPlatesTaken = 1,
        ControlWardsPlaced = 2,
    };

    public static readonly LaneTimelineStats TimelinePorDefecto = new(
        GoldAt10: 3200, GoldAt15: 5200, CsAt10: 70, CsAt15: 110, XpAt10: 4200, XpAt15: 7400);

    public ParticipantBuilder(int participantId, TeamSide equipo, Role? rol)
    {
        ParticipantId = participantId;
        Equipo = equipo;
        Rol = rol;
        Hash = HashPorDefecto(participantId);
    }

    public static PuuidHash HashPorDefecto(int participantId) =>
        PuuidHash.From(new Puuid($"jugador-{participantId:D2}".PadRight(Puuid.Length, 'x')));

    public int ParticipantId { get; }

    public TeamSide Equipo { get; }

    public Role? Rol { get; private set; }

    public PuuidHash Hash { get; private set; }

    public int ChampionId { get; private set; } = 1;

    public PerformanceStats Stats { get; private set; } = StatsPorDefecto;

    public LaneTimelineStats? Timeline { get; private set; } = TimelinePorDefecto;

    public ParticipantBuilder ConRol(Role? rol)
    {
        Rol = rol;
        return this;
    }

    public ParticipantBuilder ConHash(PuuidHash hash)
    {
        Hash = hash;
        return this;
    }

    public ParticipantBuilder ConCampeon(int championId)
    {
        ChampionId = championId;
        return this;
    }

    public ParticipantBuilder ConStats(Func<PerformanceStats, PerformanceStats> ajuste)
    {
        Stats = ajuste(Stats);
        return this;
    }

    public ParticipantBuilder ConTimeline(Func<LaneTimelineStats, LaneTimelineStats> ajuste)
    {
        Timeline = ajuste(Timeline ?? TimelinePorDefecto);
        return this;
    }

    public ParticipantBuilder SinTimeline()
    {
        Timeline = null;
        return this;
    }

    public ParticipantPerformance Build(bool gana) =>
        new(ParticipantId, Hash, Equipo, Rol, ChampionId, gana, Stats, Timeline);
}
