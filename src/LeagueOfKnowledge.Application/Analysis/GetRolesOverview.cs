using FluentValidation;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Matches;
using MediatR;

namespace LeagueOfKnowledge.Application.Analysis;

/// <summary>RF-07: estadísticas por rol, por clase dentro del rol, por cola y por rol principal/secundario.</summary>
public sealed record GetRolesOverviewQuery(Guid AccountId, AnalysisFilter Filter) : IRequest<RolesOverviewDto>;

public sealed record ClassSegmentDto(ChampionClass ChampionClass, SegmentStatsDto Stats);

public sealed record RoleSegmentDto(Role Role, RoleKind? Kind, SegmentStatsDto Stats, IReadOnlyList<ClassSegmentDto> Classes);

public sealed record QueueSegmentDto(Queue Queue, SegmentStatsDto Stats);

public sealed record RoleKindSegmentDto(RoleKind Kind, SegmentStatsDto Stats);

public sealed record RolesOverviewDto(
    Guid AccountId,
    Role? PrincipalRole,
    int ValidGames,
    int RemakesExcluded,
    int Unclassifiable,
    IReadOnlyList<RoleSegmentDto> Roles,
    IReadOnlyList<QueueSegmentDto> Queues,
    IReadOnlyList<RoleKindSegmentDto> RoleKinds);

public sealed class GetRolesOverviewValidator : AbstractValidator<GetRolesOverviewQuery>
{
    public GetRolesOverviewValidator()
    {
        RuleFor(q => q.Filter).SetValidator(new AnalysisFilterValidator());
    }
}

public sealed class GetRolesOverviewHandler(AccountAnalysisLoader loader, IReportCache cache)
    : IRequestHandler<GetRolesOverviewQuery, RolesOverviewDto>
{
    public Task<RolesOverviewDto> Handle(GetRolesOverviewQuery request, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(request.AccountId, $"roles|{request.Filter.CacheKey}", async ct =>
        {
            var analysis = await loader.LoadAsync(request.AccountId, request.Filter, ct);
            var report = analysis.Report;

            var roles = report.Stats
                .Where(s => s.Segment is { Role: not null, ChampionClass: null })
                .OrderByDescending(s => s.WinRate.Games)
                .ThenBy(s => s.Segment.Role)
                .Select(s => new RoleSegmentDto(
                    s.Segment.Role!.Value,
                    report.RoleProfile.KindOf(s.Segment.Role.Value),
                    s.ToDto(),
                    ClassesOf(report, s.Segment.Role.Value)))
                .ToList();

            return new RolesOverviewDto(
                analysis.Account.Id,
                report.RoleProfile.Principal,
                report.ValidGames,
                report.RemakesExcluded,
                report.Unclassifiable,
                roles,
                report.Stats.Where(s => s.Segment.Queue is not null)
                    .OrderBy(s => s.Segment.Queue)
                    .Select(s => new QueueSegmentDto(s.Segment.Queue!.Value, s.ToDto()))
                    .ToList(),
                report.Stats.Where(s => s.Segment.RoleKind is not null)
                    .OrderBy(s => s.Segment.RoleKind)
                    .Select(s => new RoleKindSegmentDto(s.Segment.RoleKind!.Value, s.ToDto()))
                    .ToList());
        }, cancellationToken);

    internal static IReadOnlyList<ClassSegmentDto> ClassesOf(SegmentationReport report, Role role) =>
        report.Stats
            .Where(s => s.Segment.Role == role && s.Segment.ChampionClass is not null)
            .OrderByDescending(s => s.WinRate.Games)
            .ThenBy(s => s.Segment.ChampionClass)
            .Select(s => new ClassSegmentDto(s.Segment.ChampionClass!.Value, s.ToDto()))
            .ToList();
}
