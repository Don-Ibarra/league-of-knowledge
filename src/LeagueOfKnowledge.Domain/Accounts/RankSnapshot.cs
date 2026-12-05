using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Accounts;

public enum Tier
{
    Iron,
    Bronze,
    Silver,
    Gold,
    Platinum,
    Emerald,
    Diamond,
    Master,
    Grandmaster,
    Challenger,
}

public enum Division
{
    IV = 4,
    III = 3,
    II = 2,
    I = 1,
}

/// <summary>
/// Rango y LP de League-V4 en un momento dado (RF-04). Se guarda en cada sincronización:
/// es la base de un historial de LP futuro, no se usa para inferir el pasado (ADR-007).
/// </summary>
public sealed record RankSnapshot
{
    public RankSnapshot(Queue queue, Tier tier, Division? division, int leaguePoints, int wins, int losses, DateTimeOffset takenAt)
    {
        var isApex = tier >= Tier.Master;
        if (isApex == division.HasValue)
        {
            throw new DomainValidationException(
                "RankSnapshot.DivisionInvalida",
                isApex ? "Las ligas Maestro o superiores no tienen división." : "Las ligas de Hierro a Diamante requieren división.");
        }

        if (leaguePoints < 0 || wins < 0 || losses < 0)
        {
            throw new DomainValidationException("RankSnapshot.Negativo", "LP, victorias y derrotas no pueden ser negativos.");
        }

        Queue = queue;
        Tier = tier;
        Division = division;
        LeaguePoints = leaguePoints;
        Wins = wins;
        Losses = losses;
        TakenAt = takenAt;
    }

    public Queue Queue { get; }

    public Tier Tier { get; }

    public Division? Division { get; }

    public int LeaguePoints { get; }

    public int Wins { get; }

    public int Losses { get; }

    public DateTimeOffset TakenAt { get; }
}
