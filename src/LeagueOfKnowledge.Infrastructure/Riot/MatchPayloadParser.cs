using System.Globalization;
using System.Text.Json;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Infrastructure.Riot;

/// <summary>
/// Mapea Match-V5 y Timeline-V5 al agregado <see cref="Match"/> con los campos verificados en los spikes S-02 y S-03 (§6.3).
/// Los campos de <c>challenges</c> quedan nulos si faltan: los fallbacks con campos base los aplica <c>MetricCatalog</c>.
/// Un payload incompleto o malformado sale como <see cref="DomainValidationException"/>, igual que una invariante rota,
/// para que el job lo cuente como error y siga con las demás partidas (OWASP API10).
/// </summary>
internal sealed class MatchPayloadParser : IMatchPayloadParser
{
    public const string InvalidPayloadCode = "Match.PayloadInvalido";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Match Parse(string matchJson, string? timelineJson)
    {
        var match = Deserialize<MatchPayload>(matchJson, "Match-V5");
        var frames = timelineJson is null ? null : Deserialize<TimelinePayload>(timelineJson, "Timeline-V5").Info.Frames;
        var info = match.Info;

        var queue = Queues.FromRiotQueueId(info.QueueId)
            ?? throw Invalid($"La cola {info.QueueId} no es ranked de Grieta del Invocador.");

        try
        {
            return Match.Create(
                new MatchId(match.Metadata.MatchId),
                queue,
                PatchVersion.Parse(info.GameVersion),
                DateTimeOffset.FromUnixTimeMilliseconds(info.GameStartTimestamp),
                TimeSpan.FromSeconds(info.GameDuration),
                info.Participants.Any(p => p.GameEndedInEarlySurrender),
                hasTimeline: frames is not null,
                info.Participants.Select(p => ToParticipant(p, frames)));
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException)
        {
            throw Invalid(exception.Message);
        }
    }

    private static ParticipantPerformance ToParticipant(ParticipantPayload p, IReadOnlyList<FramePayload>? frames)
    {
        var challenges = p.Challenges;
        var stats = new PerformanceStats
        {
            Kills = p.Kills,
            Deaths = p.Deaths,
            Assists = p.Assists,
            GoldEarned = p.GoldEarned,
            TotalMinionsKilled = p.TotalMinionsKilled,
            NeutralMinionsKilled = p.NeutralMinionsKilled,
            VisionScore = p.VisionScore,
            DamageToChampions = p.TotalDamageDealtToChampions,
            DamageToObjectives = p.DamageDealtToObjectives,
            DamageToBuildings = p.DamageDealtToBuildings,
            WardsKilled = p.WardsKilled,
            TimeCCingOthers = p.TimeCCingOthers,
            DragonKills = p.DragonKills,
            BaronKills = p.BaronKills,
            KillParticipation = challenges?.KillParticipation,
            TeamDamagePercentage = challenges?.TeamDamagePercentage,
            SoloKills = (int?)challenges?.SoloKills,
            TurretPlatesTaken = (int?)challenges?.TurretPlatesTaken,
            ControlWardsPlaced = (int?)challenges?.ControlWardsPlaced,
        };

        return new ParticipantPerformance(
            p.ParticipantId,
            PuuidHash.From(new Puuid(p.Puuid)),
            Enum.IsDefined((TeamSide)p.TeamId) ? (TeamSide)p.TeamId : throw Invalid($"Equipo desconocido: {p.TeamId}."),
            Roles.FromTeamPosition(p.TeamPosition),
            p.ChampionId,
            p.Win,
            stats,
            frames is null ? null : ToTimeline(frames, p.ParticipantId));
    }

    // frameInterval = 60 s (spike S-02): el frame N es el minuto N. Si la partida no llegó a ese minuto
    // o falta el participante, el valor queda nulo; nunca se imputa un cero (§6.5).
    private static LaneTimelineStats ToTimeline(IReadOnlyList<FramePayload> frames, int participantId)
    {
        var key = participantId.ToString(CultureInfo.InvariantCulture);
        ParticipantFramePayload? At(int minute) =>
            minute < frames.Count && frames[minute].ParticipantFrames.TryGetValue(key, out var frame) ? frame : null;

        var at10 = At(10);
        var at15 = At(15);
        return new LaneTimelineStats(
            GoldAt10: at10?.TotalGold,
            GoldAt15: at15?.TotalGold,
            CsAt10: at10 is null ? null : at10.MinionsKilled + at10.JungleMinionsKilled,
            CsAt15: at15 is null ? null : at15.MinionsKilled + at15.JungleMinionsKilled,
            XpAt10: at10?.Xp,
            XpAt15: at15?.Xp);
    }

    private static T Deserialize<T>(string json, string source)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Json) ?? throw Invalid($"{source} vino vacío.");
        }
        catch (JsonException exception)
        {
            throw Invalid($"{source} no tiene el formato esperado: {exception.Message}");
        }
    }

    private static DomainValidationException Invalid(string detail) => new(InvalidPayloadCode, $"Payload de Riot inválido. {detail}");

    // Solo los campos que usa el dominio; `required` hace que falte uno y falle la deserialización.
    private sealed record MatchPayload
    {
        public required MatchMetadataPayload Metadata { get; init; }
        public required MatchInfoPayload Info { get; init; }
    }

    private sealed record MatchMetadataPayload
    {
        public required string MatchId { get; init; }
    }

    private sealed record MatchInfoPayload
    {
        public required int QueueId { get; init; }
        public required string GameVersion { get; init; }
        public required long GameStartTimestamp { get; init; }
        public required long GameDuration { get; init; }
        public required IReadOnlyList<ParticipantPayload> Participants { get; init; }
    }

    private sealed record ParticipantPayload
    {
        public required int ParticipantId { get; init; }
        public required string Puuid { get; init; }
        public required int TeamId { get; init; }
        public string? TeamPosition { get; init; }
        public required int ChampionId { get; init; }
        public required bool Win { get; init; }
        public bool GameEndedInEarlySurrender { get; init; }
        public required int Kills { get; init; }
        public required int Deaths { get; init; }
        public required int Assists { get; init; }
        public required int GoldEarned { get; init; }
        public required int TotalMinionsKilled { get; init; }
        public required int NeutralMinionsKilled { get; init; }
        public required int VisionScore { get; init; }
        public required int TotalDamageDealtToChampions { get; init; }
        public required int DamageDealtToObjectives { get; init; }
        public required int DamageDealtToBuildings { get; init; }
        public required int WardsKilled { get; init; }
        public required int TimeCCingOthers { get; init; }
        public required int DragonKills { get; init; }
        public required int BaronKills { get; init; }
        public ChallengesPayload? Challenges { get; init; }
    }

    // Riot manda algunos contadores de `challenges` como número con decimales.
    private sealed record ChallengesPayload
    {
        public double? KillParticipation { get; init; }
        public double? TeamDamagePercentage { get; init; }
        public double? SoloKills { get; init; }
        public double? TurretPlatesTaken { get; init; }
        public double? ControlWardsPlaced { get; init; }
    }

    private sealed record TimelinePayload
    {
        public required TimelineInfoPayload Info { get; init; }
    }

    private sealed record TimelineInfoPayload
    {
        public required IReadOnlyList<FramePayload> Frames { get; init; }
    }

    private sealed record FramePayload
    {
        public required IReadOnlyDictionary<string, ParticipantFramePayload> ParticipantFrames { get; init; }
    }

    private sealed record ParticipantFramePayload
    {
        public required int TotalGold { get; init; }
        public required int MinionsKilled { get; init; }
        public required int JungleMinionsKilled { get; init; }
        public required int Xp { get; init; }
    }
}
