using System.Text.Json;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Tests.Fixtures;

/// <summary>
/// Carga las partidas reales anonimizadas de <c>tests/fixtures/</c> (Match-V5 + Timeline-V5) y las mapea al dominio.
/// El mapeo productivo va a vivir en Infrastructure (RiotGateway); este es el mínimo para que Domain se pruebe
/// contra datos reales, con los mismos campos verificados en los spikes S-02 y S-03.
/// </summary>
public static class RiotFixtures
{
    private static readonly string Carpeta = Path.Combine(AppContext.BaseDirectory, "fixtures");
    private static readonly Lazy<JsonElement> Manifiesto = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Carpeta, "manifest.json"))).RootElement);

    public static Puuid CuentaPuuid => new(Manifiesto.Value.GetProperty("puuidCuentaAnalizada").GetString()!);

    public static PuuidHash CuentaHash => PuuidHash.From(CuentaPuuid);

    public static IEnumerable<FixtureEsperado> Esperados() =>
        Manifiesto.Value.GetProperty("partidas").EnumerateArray().Select(p => new FixtureEsperado(
            Path.GetFileNameWithoutExtension(p.GetProperty("archivo").GetString()!),
            p.GetProperty("queueId").GetInt32(),
            p.GetProperty("parche").GetString()!,
            p.GetProperty("esRemake").GetBoolean(),
            p.GetProperty("cuentaAnalizada").GetProperty("teamPosition").GetString()!,
            p.GetProperty("cuentaAnalizada").GetProperty("win").GetBoolean()));

    public static IReadOnlyList<Match> CargarTodas() => Esperados().Select(e => Cargar(e.MatchId)).ToList();

    public static Match Cargar(string matchId)
    {
        using var partida = JsonDocument.Parse(File.ReadAllText(Path.Combine(Carpeta, "matches", $"{matchId}.json")));
        var rutaTimeline = Path.Combine(Carpeta, "timelines", $"{matchId}.json");
        using var timeline = File.Exists(rutaTimeline) ? JsonDocument.Parse(File.ReadAllText(rutaTimeline)) : null;

        var info = partida.RootElement.GetProperty("info");
        var frames = timeline?.RootElement.GetProperty("info").GetProperty("frames");

        var participantes = info.GetProperty("participants").EnumerateArray()
            .Select(p => MapearParticipante(p, frames))
            .ToList();

        return Match.Create(
            new MatchId(partida.RootElement.GetProperty("metadata").GetProperty("matchId").GetString()!),
            Queues.FromRiotQueueId(info.GetProperty("queueId").GetInt32()) ?? throw new InvalidDataException("Cola no ranked"),
            PatchVersion.Parse(info.GetProperty("gameVersion").GetString()!),
            DateTimeOffset.FromUnixTimeMilliseconds(info.GetProperty("gameStartTimestamp").GetInt64()),
            TimeSpan.FromSeconds(info.GetProperty("gameDuration").GetInt64()),
            info.GetProperty("participants").EnumerateArray().Any(p => p.GetProperty("gameEndedInEarlySurrender").GetBoolean()),
            hasTimeline: frames is not null,
            participantes);
    }

    private static ParticipantPerformance MapearParticipante(JsonElement p, JsonElement? frames)
    {
        var participantId = p.GetProperty("participantId").GetInt32();
        var challenges = p.TryGetProperty("challenges", out var c) ? c : (JsonElement?)null;

        var stats = new PerformanceStats
        {
            Kills = Int(p, "kills"),
            Deaths = Int(p, "deaths"),
            Assists = Int(p, "assists"),
            GoldEarned = Int(p, "goldEarned"),
            TotalMinionsKilled = Int(p, "totalMinionsKilled"),
            NeutralMinionsKilled = Int(p, "neutralMinionsKilled"),
            VisionScore = Int(p, "visionScore"),
            DamageToChampions = Int(p, "totalDamageDealtToChampions"),
            DamageToObjectives = Int(p, "damageDealtToObjectives"),
            DamageToBuildings = Int(p, "damageDealtToBuildings"),
            WardsKilled = Int(p, "wardsKilled"),
            TimeCCingOthers = Int(p, "timeCCingOthers"),
            DragonKills = Int(p, "dragonKills"),
            BaronKills = Int(p, "baronKills"),
            KillParticipation = Double(challenges, "killParticipation"),
            TeamDamagePercentage = Double(challenges, "teamDamagePercentage"),
            SoloKills = (int?)Double(challenges, "soloKills"),
            TurretPlatesTaken = (int?)Double(challenges, "turretPlatesTaken"),
            ControlWardsPlaced = (int?)Double(challenges, "controlWardsPlaced"),
        };

        return new ParticipantPerformance(
            participantId,
            PuuidHash.From(new Puuid(p.GetProperty("puuid").GetString()!)),
            (TeamSide)p.GetProperty("teamId").GetInt32(),
            Roles.FromTeamPosition(p.GetProperty("teamPosition").GetString()),
            p.GetProperty("championId").GetInt32(),
            p.GetProperty("win").GetBoolean(),
            stats,
            frames is null ? null : MapearTimeline(frames.Value, participantId));
    }

    // El frame N corresponde al minuto N (frameInterval = 60 s, spike S-02).
    private static LaneTimelineStats MapearTimeline(JsonElement frames, int participantId)
    {
        JsonElement? Frame(int minuto) =>
            minuto < frames.GetArrayLength()
                ? frames[minuto].GetProperty("participantFrames").GetProperty(participantId.ToString())
                : null;

        var f10 = Frame(10);
        var f15 = Frame(15);
        return new LaneTimelineStats(
            GoldAt10: f10?.GetProperty("totalGold").GetInt32(),
            GoldAt15: f15?.GetProperty("totalGold").GetInt32(),
            CsAt10: f10 is { } a ? a.GetProperty("minionsKilled").GetInt32() + a.GetProperty("jungleMinionsKilled").GetInt32() : null,
            CsAt15: f15 is { } b ? b.GetProperty("minionsKilled").GetInt32() + b.GetProperty("jungleMinionsKilled").GetInt32() : null,
            XpAt10: f10?.GetProperty("xp").GetInt32(),
            XpAt15: f15?.GetProperty("xp").GetInt32());
    }

    private static int Int(JsonElement e, string nombre) => e.GetProperty(nombre).GetInt32();

    private static double? Double(JsonElement? e, string nombre) =>
        e is { } valor && valor.TryGetProperty(nombre, out var campo) && campo.ValueKind == JsonValueKind.Number
            ? campo.GetDouble()
            : null;
}

public sealed record FixtureEsperado(string MatchId, int QueueId, string Parche, bool EsRemake, string TeamPosition, bool Gano);
