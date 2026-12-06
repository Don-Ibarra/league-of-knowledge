using FluentValidation;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;
using MediatR;

namespace LeagueOfKnowledge.Application.Analysis;

/// <summary>RF-07, RF-08, RF-09 y RF-12: detalle de un rol con comparación contra el rival, factores de victoria e insights.</summary>
public sealed record GetRoleReportQuery(Guid AccountId, Role Role, AnalysisFilter Filter) : IRequest<RoleReportDto>;

public sealed record LaneComparisonDto(
    MetricId Metric,
    string MetricName,
    MetricDirection Direction,
    MetricUnit Unit,
    int Weight,
    bool RequiresTimeline,
    int Games,
    double MeanDiff,
    double MedianDiff,
    double PercentAhead,
    double OwnMean,
    double OpponentMean);

/// <param name="IsLaneDiff">Los valores son la diferencia contra el rival de línea (métricas de timeline); si no, el valor propio.</param>
/// <param name="EffectSize">d de Cohen entre victorias y derrotas; relevante desde |d| ≥ 0,5.</param>
public sealed record WinFactorDto(
    MetricId Metric,
    string MetricName,
    MetricDirection Direction,
    MetricUnit Unit,
    bool IsLaneDiff,
    int Wins,
    int Losses,
    double WinMean,
    double LossMean,
    double EffectSize,
    EffectMagnitude Magnitude,
    bool IsRelevant);

/// <summary>RF-09: métricas ordenadas por |d|; vacías sin 8 victorias y 8 derrotas.</summary>
public sealed record WinFactorsDto(
    int Wins,
    int Losses,
    int RequiredWins,
    int RequiredLosses,
    bool IsSampleSufficient,
    IReadOnlyList<WinFactorDto> Factors,
    string Explanation);

public sealed record RoleReportDto(
    Guid AccountId,
    Role Role,
    RoleKind? Kind,
    SegmentStatsDto Stats,
    IReadOnlyList<ClassSegmentDto> Classes,
    IReadOnlyList<LaneComparisonDto> LaneComparisons,
    WinFactorsDto WinFactors,
    IReadOnlyList<InsightDto> Insights);

public sealed class GetRoleReportValidator : AbstractValidator<GetRoleReportQuery>
{
    public GetRoleReportValidator()
    {
        RuleFor(q => q.Role).IsInEnum();
        RuleFor(q => q.Filter).SetValidator(new AnalysisFilterValidator());
    }
}

public sealed class GetRoleReportHandler(AccountAnalysisLoader loader, IReportCache cache, IClock clock)
    : IRequestHandler<GetRoleReportQuery, RoleReportDto>
{
    public Task<RoleReportDto> Handle(GetRoleReportQuery request, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(request.AccountId, $"role-report|{request.Role}|{request.Filter.CacheKey}", async ct =>
        {
            var analysis = await loader.LoadAsync(request.AccountId, request.Filter, ct);
            var report = analysis.Report;
            var segment = Segment.ForRole(request.Role);
            var stats = report.StatsFor(segment)
                ?? new SegmentStats(segment, new WinRate(0, 0), SampleThresholds.Default.RequiredGames(segment));
            var games = report.GamesFor(segment);

            var comparisons = MetricCatalog.ForRole(request.Role)
                .Select(metric => LaneComparison.Compare(games, metric))
                .OfType<LaneComparisonResult>()
                .Select(c => new LaneComparisonDto(
                    c.Metric.Definition.Id,
                    c.Metric.Definition.DisplayName,
                    c.Metric.Definition.Direction,
                    c.Metric.Definition.Unit,
                    c.Metric.Weight,
                    c.Metric.Definition.RequiresTimeline,
                    c.Games,
                    c.MeanDiff,
                    c.MedianDiff,
                    c.PercentAhead,
                    c.OwnMean,
                    c.OpponentMean))
                .ToList();

            var now = clock.UtcNow;
            var insights = InsightEngine.InPriorityOrder(InsightEngine.Generate(report, now)
                    .Where(i => i.Segment.Role == request.Role)
                    .Concat(ChampionPoolAnalyzer.Analyze(request.Role, analysis.Games, now).Insights)
                    .Concat(MatchupAnalyzer.Analyze(request.Role, analysis.Games, analysis.Champions.ClassOf, now).Insights))
                .Select(i => i.ToDto(analysis.Champions))
                .ToList();

            return new RoleReportDto(
                analysis.Account.Id,
                request.Role,
                report.RoleProfile.KindOf(request.Role),
                stats.ToDto(),
                GetRolesOverviewHandler.ClassesOf(report, request.Role),
                comparisons,
                WinFactors(WinFactorAnalyzer.Analyze(segment, games)),
                insights);
        }, cancellationToken);

    private static WinFactorsDto WinFactors(WinFactorReport report) => new(
        report.Wins,
        report.Losses,
        report.RequiredWins,
        report.RequiredLosses,
        report.IsSampleSufficient,
        report.Factors.Select(f => new WinFactorDto(
            f.Metric.Definition.Id,
            f.Metric.Definition.DisplayName,
            f.Metric.Definition.Direction,
            f.Metric.Definition.Unit,
            f.IsLaneDiff,
            f.Wins,
            f.Losses,
            f.WinMean,
            f.LossMean,
            f.Effect.Value,
            f.Effect.Magnitude,
            f.IsRelevant))
            .ToList(),
        WinFactorTextRenderer.Render(report));
}
