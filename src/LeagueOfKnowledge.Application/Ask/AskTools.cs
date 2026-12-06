namespace LeagueOfKnowledge.Application.Ask;

/// <summary>
/// Herramientas de solo lectura que ve el modelo (§9.2) y su nombre para el usuario en "basado en: …" (RF-14 CA4).
/// </summary>
public static class AskTools
{
    public const string AccountSummary = "get_account_summary";
    public const string RoleReport = "get_role_report";
    public const string ChampionPool = "get_champion_pool";
    public const string ChampionStats = "get_champion_stats";
    public const string Matchups = "get_matchups";
    public const string NetWins = "get_net_wins";
    public const string BreakPoints = "get_break_points";

    /// <summary>OWASP API4 (RF-14 CA5): llamadas a herramientas permitidas por pregunta.</summary>
    public const int MaxCallsPerQuestion = 5;

    public static IReadOnlyDictionary<string, string> Labels { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [AccountSummary] = "resumen de la cuenta",
        [RoleReport] = "reporte por rol",
        [ChampionPool] = "pool de campeones",
        [ChampionStats] = "estadísticas de un campeón",
        [Matchups] = "matchups por clase",
        [NetWins] = "curva de victorias netas",
        [BreakPoints] = "puntos de quiebre",
    };
}
