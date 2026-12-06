using FluentValidation;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Analysis;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;
using MediatR;

namespace LeagueOfKnowledge.Application.Accounts;

/// <summary>RF-06: resumen de la cuenta.</summary>
public sealed record GetAccountSummaryQuery(Guid AccountId, AnalysisFilter Filter) : IRequest<AccountSummaryDto>;

public sealed record RoleShareDto(Role Role, RoleKind? Kind, int Games, double Share);

public sealed record AccountSummaryDto(
    Guid AccountId,
    string RiotId,
    int Games,
    int Wins,
    int Losses,
    int NetWins,
    WinRateDto WinRate,
    int RemakesExcluded,
    int Unclassifiable,
    IReadOnlyList<RankDto> CurrentRanks,
    IReadOnlyList<RoleShareDto> Roles,
    Role? PrincipalRole,
    IReadOnlyList<InsightDto> TopInsights);

public sealed class GetAccountSummaryValidator : AbstractValidator<GetAccountSummaryQuery>
{
    public GetAccountSummaryValidator()
    {
        RuleFor(q => q.Filter).SetValidator(new AnalysisFilterValidator());
    }
}

public sealed class GetAccountSummaryHandler(AccountAnalysisLoader loader, IReportCache cache, IClock clock)
    : IRequestHandler<GetAccountSummaryQuery, AccountSummaryDto>
{
    public const int TopInsights = 3;

    public Task<AccountSummaryDto> Handle(GetAccountSummaryQuery request, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(request.AccountId, $"summary|{request.Filter.CacheKey}", async ct =>
        {
            var analysis = await loader.LoadAsync(request.AccountId, request.Filter, ct);
            var report = analysis.Report;
            var wins = (report.ValidGames + report.NetWins) / 2;
            var winRate = new WinRate(wins, report.ValidGames);
            var profile = report.RoleProfile;

            return new AccountSummaryDto(
                analysis.Account.Id,
                analysis.Account.RiotId.ToString(),
                report.ValidGames,
                wins,
                winRate.Losses,
                report.NetWins,
                winRate.ToDto(),
                report.RemakesExcluded,
                report.Unclassifiable,
                analysis.Account.CurrentRanks(),
                profile.GamesByRole
                    .OrderByDescending(r => r.Key == profile.Principal)
                    .ThenBy(r => profile.Secondary.ToList().IndexOf(r.Key))
                    .Select(r => new RoleShareDto(r.Key, profile.KindOf(r.Key), r.Value, (double)r.Value / report.ValidGames))
                    .ToList(),
                profile.Principal,
                InsightEngine.Generate(report, clock.UtcNow).Take(TopInsights).Select(i => i.ToDto()).ToList());
        }, cancellationToken);
}
