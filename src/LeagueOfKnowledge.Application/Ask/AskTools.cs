namespace LeagueOfKnowledge.Application.Ask;

/// <summary>
/// Herramientas de solo lectura que ve el modelo (§9.2) y su nombre para el usuario en "basado en: …" (RF-14 CA4).
/// <c>get_champion_pool</c>, <c>get_champion_stats</c> y <c>get_matchups</c> se suman cuando existan sus queries (#21, #22).
/// </summary>
public static class AskTools
{
    public const string AccountSummary = "get_account_summary";
    public const string RoleReport = "get_role_report";
    public const string NetWins = "get_net_wins";
    public const string BreakPoints = "get_break_points";

    /// <summary>OWASP API4 (RF-14 CA5): llamadas a herramientas permitidas por pregunta.</summary>
    public const int MaxCallsPerQuestion = 5;

    public static IReadOnlyDictionary<string, string> Labels { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [AccountSummary] = "resumen de la cuenta",
        [RoleReport] = "reporte por rol",
        [NetWins] = "curva de victorias netas",
        [BreakPoints] = "puntos de quiebre",
    };
}
