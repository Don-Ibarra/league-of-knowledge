namespace LeagueOfKnowledge.Domain.Analysis;

/// <summary>Muestra mínima para afirmar algo (§6.6). Configurable; los valores por defecto son los de la spec.</summary>
public sealed record SampleThresholds(
    int RoleGames = 15,
    int SubSegmentGames = 15,
    int ChampionGames = 10,
    int WinFactorWins = 8,
    int WinFactorLosses = 8,
    int ChampionTrendGames = 20,
    int BreakPointGamesPerSide = 30,
    int BreakPointMinDistance = 25)
{
    public static SampleThresholds Default { get; } = new();

    public int RequiredGames(Segment segment) =>
        segment.ChampionId is not null ? ChampionGames
        : segment.IsSubSegment ? SubSegmentGames
        : RoleGames;
}
