namespace LeagueOfKnowledge.Domain.Common;

/// <summary>
/// Intervalo de confianza de Wilson para una proporción. Se usa en lugar del intervalo normal
/// porque se comporta bien con muestras chicas y proporciones cercanas a 0 o 1, que son la norma
/// al segmentar una cuenta por rol, clase o campeón.
/// </summary>
public static class WilsonInterval
{
    /// <summary>z para un 95 % de confianza.</summary>
    public const double Z95 = 1.959963984540054;

    public static (double Lower, double Upper) Compute(int successes, int trials, double z = Z95)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(trials);
        ArgumentOutOfRangeException.ThrowIfNegative(successes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(successes, trials);

        if (trials == 0)
        {
            return (0, 1);
        }

        double n = trials;
        var p = successes / n;
        var z2 = z * z;
        var denominator = 1 + z2 / n;
        var center = (p + z2 / (2 * n)) / denominator;
        var margin = z * Math.Sqrt(p * (1 - p) / n + z2 / (4 * n * n)) / denominator;

        var lower = successes == 0 ? 0 : Math.Max(0, center - margin);
        var upper = successes == trials ? 1 : Math.Min(1, center + margin);
        return (lower, upper);
    }
}
