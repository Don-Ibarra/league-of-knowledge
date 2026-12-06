using FluentValidation;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;
using MediatR;

namespace LeagueOfKnowledge.Application.Analysis;

/// <summary>RF-07, RF-08 y RF-12: detalle de un rol con comparación contra el rival de línea e insights.</summary>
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

public sealed record RoleReportDto(
    Guid AccountId,
    Role Role,
    RoleKind? Kind,
    SegmentStatsDto Stats,
    IReadOnlyList<ClassSegmentDto> Classes,
    IReadOnlyList<LaneComparisonDto> LaneComparisons,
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

            var insights = InsightEngine.Generate(report, clock.UtcNow)
                .Where(i => i.Segment.Role == request.Role)
                .Select(i => i.ToDto())
                .ToList();

            return new RoleReportDto(
                analysis.Account.Id,
                request.Role,
                report.RoleProfile.KindOf(request.Role),
                stats.ToDto(),
                GetRolesOverviewHandler.ClassesOf(report, request.Role),
                comparisons,
                insights);
        }, cancellationToken);
}
