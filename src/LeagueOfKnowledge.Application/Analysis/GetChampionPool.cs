using FluentValidation;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Matches;
using MediatR;

namespace LeagueOfKnowledge.Application.Analysis;

/// <summary>RF-10: pool de campeones de un rol. Con <paramref name="ChampionName"/> devuelve solo ese campeón (tool <c>get_champion_stats</c>).</summary>
public sealed record GetChampionPoolQuery(Guid AccountId, Role Role, AnalysisFilter Filter, string? ChampionName = null) : IRequest<ChampionPoolDto>;

public sealed record ChampionTrendDto(double EarlierWinRate, double RecentWinRate, double Change);

/// <param name="Name">Nombre del catálogo (es_AR); null si el campeón todavía no está en el catálogo.</param>
/// <param name="GoldAt15LaneDiff">Diferencia media de oro al 15 contra el rival de línea; null sin partidas comparables.</param>
/// <param name="Trend">Solo con 20 partidas o más.</param>
public sealed record ChampionPoolEntryDto(
    int ChampionId,
    string? Name,
    int Games,
    int Wins,
    int Losses,
    int NetWins,
    WinRateDto WinRate,
    double? GoldAt15LaneDiff,
    int LaneDiffGames,
    ChampionTier Tier,
    ChampionTrendDto? Trend);

/// <param name="RequiredGames">Partidas para clasificar un campeón; con menos queda <c>SinEvidencia</c>.</param>
public sealed record ChampionPoolDto(
    Guid AccountId,
    Role Role,
    int RequiredGames,
    IReadOnlyList<ChampionPoolEntryDto> Champions,
    IReadOnlyList<InsightDto> Insights);

public sealed class GetChampionPoolValidator : AbstractValidator<GetChampionPoolQuery>
{
    public const int MaxChampionNameLength = 50;

    public GetChampionPoolValidator()
    {
        RuleFor(q => q.Role).IsInEnum();
        RuleFor(q => q.Filter).SetValidator(new AnalysisFilterValidator());
        RuleFor(q => q.ChampionName).MaximumLength(MaxChampionNameLength);
    }
}

public sealed class GetChampionPoolHandler(AccountAnalysisLoader loader, IReportCache cache, IClock clock)
    : IRequestHandler<GetChampionPoolQuery, ChampionPoolDto>
{
    public async Task<ChampionPoolDto> Handle(GetChampionPoolQuery request, CancellationToken cancellationToken)
    {
        // Se cachea el pool completo del rol; el filtro por nombre se aplica sobre la copia cacheada.
        var pool = await cache.GetOrCreateAsync(request.AccountId, $"champion-pool|{request.Role}|{request.Filter.CacheKey}", async ct =>
        {
            var analysis = await loader.LoadAsync(request.AccountId, request.Filter, ct);
            return ToDto(analysis, ChampionPoolAnalyzer.Analyze(request.Role, analysis.Games, clock.UtcNow));
        }, cancellationToken);

        if (string.IsNullOrWhiteSpace(request.ChampionName))
        {
            return pool;
        }

        var champions = pool.Champions.Where(c => ChampionNames.Matches(c.Name, request.ChampionName)).ToList();
        var ids = champions.Select(c => c.ChampionId).ToHashSet();
        return pool with { Champions = champions, Insights = pool.Insights.Where(i => i.ChampionId is { } id && ids.Contains(id)).ToList() };
    }

    private static ChampionPoolDto ToDto(AccountAnalysis analysis, ChampionPool pool) => new(
        analysis.Account.Id,
        pool.Role,
        SampleThresholds.Default.ChampionGames,
        pool.Champions.Select(c => new ChampionPoolEntryDto(
            c.ChampionId,
            analysis.Champions.NameOf(c.ChampionId),
            c.WinRate.Games,
            c.WinRate.Wins,
            c.WinRate.Losses,
            c.NetWins,
            c.WinRate.ToDto(),
            c.GoldAt15LaneDiff,
            c.LaneDiffGames,
            c.Tier,
            c.Trend is { } trend ? new ChampionTrendDto(trend.Earlier.Value, trend.Recent.Value, trend.Change) : null))
            .ToList(),
        pool.Insights.Select(i => i.ToDto(analysis.Champions)).ToList());
}
