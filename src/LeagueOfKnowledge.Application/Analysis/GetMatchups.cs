using FluentValidation;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Matches;
using MediatR;

namespace LeagueOfKnowledge.Application.Analysis;

/// <summary>RF-11: rendimiento de un rol según la clase del rival de línea.</summary>
public sealed record GetMatchupsQuery(Guid AccountId, Role Role, AnalysisFilter Filter) : IRequest<MatchupsDto>;

/// <param name="GoldAt15LaneDiff">Diferencia media de oro al 15 contra el rival de línea; null sin partidas comparables.</param>
public sealed record ClassMatchupDto(
    ChampionClass OpponentClass,
    int Games,
    int Wins,
    int Losses,
    int NetWins,
    WinRateDto WinRate,
    double? GoldAt15LaneDiff,
    int LaneDiffGames);

/// <param name="Profile"><c>Seguro</c> para elegir temprano, <c>DependeDelMatchup</c>, <c>SinVentaja</c> o <c>SinEvidencia</c>.</param>
public sealed record ChampionMatchupsDto(
    int ChampionId,
    string? Name,
    int Games,
    int Wins,
    int Losses,
    int NetWins,
    WinRateDto WinRate,
    MatchupProfile Profile,
    IReadOnlyList<ClassMatchupDto> ByOpponentClass);

/// <param name="GamesWithoutOpponentClass">Partidas del rol sin rival de línea único o con un rival fuera del catálogo.</param>
public sealed record MatchupsDto(
    Guid AccountId,
    Role Role,
    int GamesWithoutOpponentClass,
    IReadOnlyList<ClassMatchupDto> ByOpponentClass,
    IReadOnlyList<ChampionMatchupsDto> Champions,
    IReadOnlyList<InsightDto> Insights);

public sealed class GetMatchupsValidator : AbstractValidator<GetMatchupsQuery>
{
    public GetMatchupsValidator()
    {
        RuleFor(q => q.Role).IsInEnum();
        RuleFor(q => q.Filter).SetValidator(new AnalysisFilterValidator());
    }
}

public sealed class GetMatchupsHandler(AccountAnalysisLoader loader, IReportCache cache, IClock clock)
    : IRequestHandler<GetMatchupsQuery, MatchupsDto>
{
    public Task<MatchupsDto> Handle(GetMatchupsQuery request, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(request.AccountId, $"matchups|{request.Role}|{request.Filter.CacheKey}", async ct =>
        {
            var analysis = await loader.LoadAsync(request.AccountId, request.Filter, ct);
            var report = MatchupAnalyzer.Analyze(request.Role, analysis.Games, analysis.Champions.ClassOf, clock.UtcNow);

            return new MatchupsDto(
                analysis.Account.Id,
                report.Role,
                report.GamesWithoutOpponentClass,
                report.ByOpponentClass.Select(ToDto).ToList(),
                report.Champions.Select(c => new ChampionMatchupsDto(
                    c.ChampionId,
                    analysis.Champions.NameOf(c.ChampionId),
                    c.WinRate.Games,
                    c.WinRate.Wins,
                    c.WinRate.Losses,
                    c.WinRate.NetWins,
                    c.WinRate.ToDto(),
                    c.Profile,
                    c.ByOpponentClass.Select(ToDto).ToList()))
                    .ToList(),
                report.Insights.Select(i => i.ToDto(analysis.Champions)).ToList());
        }, cancellationToken);

    private static ClassMatchupDto ToDto(ClassMatchup matchup) => new(
        matchup.OpponentClass,
        matchup.WinRate.Games,
        matchup.WinRate.Wins,
        matchup.WinRate.Losses,
        matchup.WinRate.NetWins,
        matchup.WinRate.ToDto(),
        matchup.GoldAt15LaneDiff,
        matchup.LaneDiffGames);
}
