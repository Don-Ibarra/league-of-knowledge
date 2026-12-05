using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Analysis;

/// <summary>Proporción de victorias con su intervalo de Wilson al 95 %.</summary>
public sealed record WinRate
{
    public WinRate(int Wins, int Games)
    {
        if (Games < 0 || Wins < 0 || Wins > Games)
        {
            throw new DomainValidationException("WinRate.Invalido", "Las victorias deben estar entre 0 y la cantidad de partidas.");
        }

        this.Wins = Wins;
        this.Games = Games;
        (WilsonLower, WilsonUpper) = WilsonInterval.Compute(Wins, Games);
    }

    public int Wins { get; }

    public int Games { get; }

    public int Losses => Games - Wins;

    /// <summary>Victorias − derrotas (ADR-007).</summary>
    public int NetWins => Wins - Losses;

    /// <summary>0 cuando no hay partidas; en ese caso el intervalo [0, 1] expresa que no se sabe nada.</summary>
    public double Value => Games == 0 ? 0 : (double)Wins / Games;

    public double WilsonLower { get; }

    public double WilsonUpper { get; }
}
