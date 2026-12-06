using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Application.Common;

// DTOs de salida de Application: proyecciones planas, nunca entidades de dominio (§7.1).

public sealed record WinRateDto(double Value, double WilsonLower, double WilsonUpper);

public sealed record SegmentStatsDto(
    int Games, int Wins, int Losses, int NetWins, WinRateDto WinRate, bool IsSampleSufficient, int RequiredGames);

public sealed record RankDto(Queue Queue, Tier Tier, Division? Division, int LeaguePoints, int Wins, int Losses, DateTimeOffset TakenAt);

public sealed record AccountDto(
    Guid Id, string RiotId, Platform Platform, DateTimeOffset RegisteredAt, DateTimeOffset? LastSyncedAt, IReadOnlyList<RankDto> CurrentRanks);

/// <param name="EarlierWinRate">Winrate de las primeras partidas de una tendencia (insight de tipo Tendencia).</param>
/// <param name="RecentWinRate">Winrate de las últimas partidas de una tendencia.</param>
public sealed record InsightEvidenceDto(
    int Games,
    MetricId? Metric,
    string? MetricName,
    double? OwnValue,
    double? OpponentValue,
    double? PercentAhead,
    double? EarlierWinRate,
    double? RecentWinRate);

/// <summary>Insight con su texto ya generado por las plantillas (RF-12 CA2) y su evidencia para expandir (RF-16 CA2).</summary>
public sealed record InsightDto(
    InsightType Type,
    int Priority,
    string Segment,
    Role? Role,
    ChampionClass? ChampionClass,
    int? ChampionId,
    string? ChampionName,
    ChampionClass? OpponentClass,
    bool SuggestsAbandoning,
    string Text,
    InsightEvidenceDto Evidence);

internal static class DtoMapping
{
    private static readonly Queue[] RankedQueues = [Queue.Solo, Queue.Flex];

    public static WinRateDto ToDto(this WinRate winRate) => new(winRate.Value, winRate.WilsonLower, winRate.WilsonUpper);

    public static SegmentStatsDto ToDto(this SegmentStats stats) => new(
        stats.WinRate.Games, stats.WinRate.Wins, stats.WinRate.Losses, stats.NetWins, stats.WinRate.ToDto(),
        stats.IsSampleSufficient, stats.RequiredGames);

    public static RankDto ToDto(this RankSnapshot rank) =>
        new(rank.Queue, rank.Tier, rank.Division, rank.LeaguePoints, rank.Wins, rank.Losses, rank.TakenAt);

    public static IReadOnlyList<RankDto> CurrentRanks(this TrackedAccount account) =>
        RankedQueues.Select(account.CurrentRank).OfType<RankSnapshot>().Select(ToDto).ToList();

    public static AccountDto ToDto(this TrackedAccount account) => new(
        account.Id, account.RiotId.ToString(), account.Platform, account.RegisteredAt, account.LastSyncedAt, account.CurrentRanks());

    public static InsightDto ToDto(this Insight insight) => insight.ToDto(ChampionClassCatalog.Empty);

    /// <param name="champions">Para nombrar a los campeones de los insights de Pool, Tendencia y Matchup.</param>
    public static InsightDto ToDto(this Insight insight, ChampionClassCatalog champions)
    {
        var evidence = insight.Evidence;
        var championId = insight.Segment.ChampionId;
        return new InsightDto(
            insight.Type,
            insight.Priority,
            InsightTextRenderer.Describe(insight.Segment, champions.NameOf),
            insight.Segment.Role,
            insight.Segment.ChampionClass,
            championId,
            championId is { } id ? champions.NameOf(id) : null,
            insight.Segment.OpponentClass,
            insight.SuggestsAbandoning,
            InsightTextRenderer.Render(insight, champions.NameOf),
            new InsightEvidenceDto(
                evidence.Games,
                evidence.Metric,
                evidence.Metric is { } metric ? MetricCatalog.Get(metric).DisplayName : null,
                evidence.OwnValue,
                evidence.OpponentValue,
                evidence.PercentAhead,
                evidence.EarlierWinRate,
                evidence.RecentWinRate));
    }
}
