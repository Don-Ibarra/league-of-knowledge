using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Analysis;

public sealed record NetWinsPoint(MatchId MatchId, DateTimeOffset StartedAt, bool Win, int Cumulative);

/// <summary>Semana ISO (lunes a domingo, UTC).</summary>
public sealed record NetWinsWeek(DateOnly WeekStart, int Games, int Wins, int Losses, int CumulativeAtEnd)
{
    public int NetWins => Wins - Losses;
}

/// <summary>Curva de victorias netas (ADR-007, RF-13 CA1): por partida y agregada por semana. Sin remakes.</summary>
public sealed class NetWinsCurve
{
    private NetWinsCurve(IReadOnlyList<NetWinsPoint> points, IReadOnlyList<NetWinsWeek> weekly)
    {
        Points = points;
        Weekly = weekly;
    }

    public IReadOnlyList<NetWinsPoint> Points { get; }

    public IReadOnlyList<NetWinsWeek> Weekly { get; }

    public int Total => Points.Count == 0 ? 0 : Points[^1].Cumulative;

    public static NetWinsCurve Build(IEnumerable<AccountMatch> games)
    {
        var cumulative = 0;
        var points = games
            .Where(g => !g.Match.IsRemake)
            .OrderBy(g => g.Match.StartedAt)
            .Select(g => new NetWinsPoint(g.Match.Id, g.Match.StartedAt, g.Win, cumulative += g.Win ? 1 : -1))
            .ToList();

        var weekly = points
            .GroupBy(p => WeekStart(p.StartedAt))
            .OrderBy(g => g.Key)
            .Select(g => new NetWinsWeek(g.Key, g.Count(), g.Count(p => p.Win), g.Count(p => !p.Win), g.Last().Cumulative))
            .ToList();

        return new NetWinsCurve(points, weekly);
    }

    private static DateOnly WeekStart(DateTimeOffset instant)
    {
        var date = DateOnly.FromDateTime(instant.UtcDateTime);
        var daysSinceMonday = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-daysSinceMonday);
    }
}
