using FluentValidation;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;
using MediatR;

namespace LeagueOfKnowledge.Application.Analysis;

/// <summary>RF-13 CA2–CA4: hasta 3 puntos de quiebre de la curva de victorias netas, con lo que cambió alrededor.</summary>
public sealed record GetBreakPointsQuery(Guid AccountId, AnalysisFilter Filter) : IRequest<BreakPointsDto>;

public sealed record RoleShareChangeDto(Role Role, double Before, double After);

public sealed record ClassShareChangeDto(ChampionClass ChampionClass, double Before, double After);

public sealed record ChampionChangeDto(int ChampionId, string? Name, int GamesBefore, int GamesAfter);

public sealed record MetricChangeDto(MetricId Metric, string Name, double Before, double After);

/// <param name="GameNumber">Posición (desde 1) de la partida entre las válidas, en orden cronológico.</param>
/// <param name="SlopeBefore">Victorias netas por partida en la ventana móvil previa.</param>
/// <param name="NetPerGameBefore">Victorias netas por partida en las partidas comparadas antes del punto.</param>
public sealed record BreakPointDto(
    int GameNumber,
    string MatchId,
    DateTimeOffset StartedAt,
    double SlopeBefore,
    double SlopeAfter,
    int GamesCompared,
    double NetPerGameBefore,
    double NetPerGameAfter,
    IReadOnlyList<RoleShareChangeDto> Roles,
    IReadOnlyList<ClassShareChangeDto> Classes,
    IReadOnlyList<ChampionChangeDto> ChampionsStarted,
    IReadOnlyList<ChampionChangeDto> ChampionsDropped,
    IReadOnlyList<MetricChangeDto> Metrics,
    string Explanation);

/// <param name="MinimumGames">Partidas válidas necesarias para buscar puntos de quiebre.</param>
public sealed record BreakPointsDto(Guid AccountId, int Games, int MinimumGames, IReadOnlyList<BreakPointDto> Points);

public sealed class GetBreakPointsValidator : AbstractValidator<GetBreakPointsQuery>
{
    public GetBreakPointsValidator()
    {
        RuleFor(q => q.Filter).SetValidator(new AnalysisFilterValidator());
    }
}

public sealed class GetBreakPointsHandler(AccountAnalysisLoader loader, IReportCache cache)
    : IRequestHandler<GetBreakPointsQuery, BreakPointsDto>
{
    public Task<BreakPointsDto> Handle(GetBreakPointsQuery request, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(request.AccountId, $"break-points|{request.Filter.CacheKey}", async ct =>
        {
            var analysis = await loader.LoadAsync(request.AccountId, request.Filter, ct);
            var catalog = analysis.Champions;
            var games = analysis.Matches
                .Select(m => AccountMatch.Of(m, analysis.Account.PuuidHash))
                .OfType<AccountMatch>()
                .ToList();
            var settings = BreakPointSettings.Default;
            var points = BreakPointDetector.Detect(games, catalog.ClassOf, settings);

            return new BreakPointsDto(
                analysis.Account.Id,
                games.Count(g => !g.Match.IsRemake && g.Role is not null),
                2 * settings.ComparisonSpan,
                points.Select(p => ToDto(p, catalog)).ToList());
        }, cancellationToken);

    private static BreakPointDto ToDto(BreakPoint point, ChampionClassCatalog catalog)
    {
        var comparison = point.Comparison;
        ChampionChangeDto Champion(ChampionChange c) => new(c.ChampionId, catalog.NameOf(c.ChampionId), c.GamesBefore, c.GamesAfter);

        return new BreakPointDto(
            point.GameIndex + 1,
            point.MatchId.Value,
            point.StartedAt,
            point.SlopeBefore,
            point.SlopeAfter,
            comparison.GamesBefore,
            comparison.NetPerGameBefore,
            comparison.NetPerGameAfter,
            comparison.Roles.Select(r => new RoleShareChangeDto(r.Key, r.Before, r.After)).ToList(),
            comparison.Classes.Select(c => new ClassShareChangeDto(c.Key, c.Before, c.After)).ToList(),
            comparison.ChampionsStarted.Select(Champion).ToList(),
            comparison.ChampionsDropped.Select(Champion).ToList(),
            comparison.Metrics.Select(m => new MetricChangeDto(m.Metric, MetricCatalog.Get(m.Metric).DisplayName, m.Before, m.After)).ToList(),
            BreakPointTextRenderer.Render(point, catalog.NameOf));
    }
}
