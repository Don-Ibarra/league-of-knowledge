using FluentValidation;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Matches;
using MediatR;

namespace LeagueOfKnowledge.Application.Analysis;

/// <summary>RF-13 CA1: curva de victorias netas por partida y por semana, filtrable por cola, rol y fechas.</summary>
public sealed record GetNetWinsCurveQuery(Guid AccountId, AnalysisFilter Filter, Role? Role = null) : IRequest<NetWinsCurveDto>;

public sealed record NetWinsPointDto(string MatchId, DateTimeOffset StartedAt, bool Win, int Cumulative);

public sealed record NetWinsWeekDto(DateOnly WeekStart, int Games, int Wins, int Losses, int NetWins, int CumulativeAtEnd);

public sealed record NetWinsCurveDto(Guid AccountId, Role? Role, int Total, IReadOnlyList<NetWinsPointDto> Points, IReadOnlyList<NetWinsWeekDto> Weekly);

public sealed class GetNetWinsCurveValidator : AbstractValidator<GetNetWinsCurveQuery>
{
    public GetNetWinsCurveValidator()
    {
        RuleFor(q => q.Role).IsInEnum().When(q => q.Role is not null);
        RuleFor(q => q.Filter).SetValidator(new AnalysisFilterValidator());
    }
}

public sealed class GetNetWinsCurveHandler(AccountAnalysisLoader loader, IReportCache cache)
    : IRequestHandler<GetNetWinsCurveQuery, NetWinsCurveDto>
{
    public Task<NetWinsCurveDto> Handle(GetNetWinsCurveQuery request, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(request.AccountId, $"net-wins|{request.Role}|{request.Filter.CacheKey}", async ct =>
        {
            var analysis = await loader.LoadAsync(request.AccountId, request.Filter, ct);

            // Mismas partidas válidas que el resto del análisis (§6.5, regla 6): sin remakes y con rol.
            var games = analysis.Matches
                .Select(m => AccountMatch.Of(m, analysis.Account.PuuidHash))
                .OfType<AccountMatch>()
                .Where(g => g.Role is not null && (request.Role is null || g.Role == request.Role));
            var curve = NetWinsCurve.Build(games);

            return new NetWinsCurveDto(
                analysis.Account.Id,
                request.Role,
                curve.Total,
                curve.Points.Select(p => new NetWinsPointDto(p.MatchId.Value, p.StartedAt, p.Win, p.Cumulative)).ToList(),
                curve.Weekly.Select(w => new NetWinsWeekDto(w.WeekStart, w.Games, w.Wins, w.Losses, w.NetWins, w.CumulativeAtEnd)).ToList());
        }, cancellationToken);
}
