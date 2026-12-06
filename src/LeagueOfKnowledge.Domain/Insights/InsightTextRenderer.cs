using System.Globalization;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Insights;

/// <summary>
/// Plantillas en español rioplatense para cada insight (RF-12 CA2). Sin IA: todo número sale de la evidencia.
/// Hablan solo de la cuenta y de "tu rival de línea" en abstracto, nunca de compañeros (R4).
/// </summary>
public static class InsightTextRenderer
{
    internal static readonly CultureInfo EsAr = CultureInfo.GetCultureInfo("es-AR");

    private static readonly Func<int, string?> NoNames = _ => null;

    public static string Render(Insight insight) => Render(insight, NoNames);

    /// <param name="championName">Nombre visible de un campeón; sin nombre se usa "el campeón {id}".</param>
    public static string Render(Insight insight, Func<int, string?> championName)
    {
        var segment = Capitalize(Describe(insight.Segment, championName));
        var evidence = insight.Evidence;
        var winRate = insight.Context.WinRate;

        return (insight.Type, evidence.Metric) switch
        {
            (InsightType.MuestraInsuficiente, _) =>
                $"{segment} tenés {Games(winRate.Games)}: hacen falta {insight.Context.RequiredGames} para sacar conclusiones.",

            (InsightType.Fortaleza, null) =>
                $"{segment} llevás {Signed(winRate.NetWins)} victorias netas en {Games(winRate.Games)} " +
                $"({winRate.Wins} ganadas, {winRate.Losses} perdidas; winrate {Percent(winRate.Value)}). Es un punto fuerte: seguí por ahí.",

            (InsightType.Ajuste, null) when insight.SuggestsAbandoning =>
                $"{segment} llevás {Signed(winRate.NetWins)} victorias netas en {Games(winRate.Games)} " +
                $"(winrate {Percent(winRate.Value)}, como mucho {Percent(winRate.WilsonUpper)} con 95 % de confianza). " +
                "Considerá jugarlo menos mientras ajustás lo demás.",

            (InsightType.Ajuste, { } metric) =>
                $"{segment}, en {MetricCatalog.Get(metric).DisplayName} tu rival de línea te saca ventaja: " +
                $"promediás {Value(metric, evidence.OwnValue)} contra {Value(metric, evidence.OpponentValue)} " +
                $"y lo superás en el {Percent(evidence.PercentAhead)} de {Games(evidence.Games)}. Es lo primero para trabajar.",

            (InsightType.Fortaleza, { } metric) =>
                $"{segment} le ganás a tu rival de línea en {MetricCatalog.Get(metric).DisplayName}: " +
                $"{Value(metric, evidence.OwnValue)} contra {Value(metric, evidence.OpponentValue)}, " +
                $"mejor en el {Percent(evidence.PercentAhead)} de {Games(evidence.Games)}.",

            (InsightType.Pool, _) when insight.SuggestsAbandoning =>
                $"{segment} llevás {Signed(winRate.NetWins)} victorias netas en {Games(winRate.Games)} " +
                $"(winrate {Percent(winRate.Value)}, como mucho {Percent(winRate.WilsonUpper)} con 95 % de confianza). " +
                "Considerá dejarlo en pausa mientras afinás el resto del pool.",

            (InsightType.Pool, _) =>
                $"{segment} llevás {Signed(winRate.NetWins)} victorias netas en {Games(winRate.Games)} " +
                $"(winrate {Percent(winRate.Value)}, al menos {Percent(winRate.WilsonLower)} con 95 % de confianza). " +
                "Es un campeón fuerte de tu pool.",

            (InsightType.Tendencia, _) =>
                $"{segment} tus últimas {ChampionPoolAnalyzer.TrendWindow} partidas tienen winrate {Percent(evidence.RecentWinRate)}, " +
                $"contra {Percent(evidence.EarlierWinRate)} de las primeras {ChampionPoolAnalyzer.TrendWindow}. " +
                (evidence.RecentWinRate > evidence.EarlierWinRate
                    ? "Viene en subida."
                    : "Viene en baja: revisá qué cambió en tus últimas partidas."),

            (InsightType.Matchup, _) when insight.Segment.OpponentClass is not null =>
                $"{segment} llevás {Signed(winRate.NetWins)} victorias netas en {Games(winRate.Games)} " +
                (winRate.WilsonUpper < 0.5
                    ? $"(winrate {Percent(winRate.Value)}, como mucho {Percent(winRate.WilsonUpper)} con 95 % de confianza). " +
                      "Es un tipo de rival que te cuesta: preparalo antes de la partida."
                    : $"(winrate {Percent(winRate.Value)}, al menos {Percent(winRate.WilsonLower)} con 95 % de confianza). " +
                      "Es un tipo de rival contra el que te va bien."),

            (InsightType.Matchup, _) when evidence is { Strongest: { } strongest, Weakest: { } weakest } =>
                $"{segment} el resultado depende del matchup: winrate {Percent(strongest.WinRate.Value)} contra " +
                $"{ClassName(strongest.OpponentClass)} y {Percent(weakest.WinRate.Value)} contra {ClassName(weakest.OpponentClass)}. " +
                "Elegilo cuando ya sepas contra quién jugás.",

            (InsightType.Matchup, _) =>
                $"{segment} ganás la mitad o más contra todas las clases que enfrentaste seguido ({Games(winRate.Games)}): " +
                "es una opción segura para elegir temprano.",

            _ => throw new NotSupportedException($"No hay plantilla para insights de tipo {insight.Type} con esta evidencia."),
        };
    }

    /// <summary>Describe un segmento como complemento de lugar: "con magos en bot", "en Flex".</summary>
    public static string Describe(Segment segment) => Describe(segment, NoNames);

    /// <summary>Como <see cref="Describe(Segment)"/>, con el nombre del campeón: "con Brand en soporte", "contra tanques en top".</summary>
    public static string Describe(Segment segment, Func<int, string?> championName)
    {
        var parts = new List<string>();
        if (segment.ChampionId is { } championId)
        {
            parts.Add($"con {championName(championId) ?? $"el campeón {championId}"}");
        }

        if (segment.ChampionClass is { } championClass)
        {
            parts.Add($"con {ClassName(championClass)}");
        }

        if (segment.OpponentClass is { } opponentClass)
        {
            parts.Add($"contra {ClassName(opponentClass)}");
        }

        if (segment.Role is { } role)
        {
            parts.Add($"en {RoleName(role)}");
        }

        if (segment.Queue is { } queue)
        {
            parts.Add(queue == Queue.Solo ? "en Solo/Duo" : "en Flex");
        }

        if (segment.RoleKind is { } kind)
        {
            parts.Add(kind == RoleKind.Principal ? "en tu rol principal" : "en tus roles secundarios");
        }

        var text = parts.Count == 0 ? "en todas tus partidas" : string.Join(' ', parts);
        if (segment.Period is { } period)
        {
            // El período es [From, To): el último día incluido es el anterior a To.
            text += $" (del {period.From.ToString("dd/MM/yyyy", EsAr)} al {period.To.AddDays(-1).ToString("dd/MM/yyyy", EsAr)})";
        }

        return text;
    }

    internal static string RoleName(Role role) => role switch
    {
        Role.Top => "top",
        Role.Jungle => "jungla",
        Role.Mid => "mid",
        Role.Bottom => "bot",
        Role.Support => "soporte",
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };

    internal static string ClassName(ChampionClass championClass) => championClass switch
    {
        ChampionClass.Fighter => "luchadores",
        ChampionClass.Mage => "magos",
        ChampionClass.Assassin => "asesinos",
        ChampionClass.Tank => "tanques",
        ChampionClass.Marksman => "tiradores",
        ChampionClass.Support => "campeones de soporte",
        _ => throw new ArgumentOutOfRangeException(nameof(championClass)),
    };

    private static string Games(int count) => count == 1 ? "1 partida" : $"{count} partidas";

    private static string Signed(int value) => value switch
    {
        > 0 => $"+{value}",
        < 0 => $"−{-value}",
        _ => "0",
    };

    internal static string Percent(double? ratio) => $"{(ratio ?? 0) * 100:0.#} %".Replace('.', ',');

    internal static string Value(MetricId metric, double? value) =>
        MetricCatalog.Get(metric).Unit == MetricUnit.Ratio ? Percent(value) : (value ?? 0).ToString("0.#", EsAr);

    /// <summary>Valor con signo explícito ("+800", "−400"), para diferencias contra el rival.</summary>
    internal static string SignedValue(MetricId metric, double value)
    {
        var text = Value(metric, Math.Abs(value));
        return text is "0" or "0 %" ? text : (value > 0 ? "+" : "−") + text;
    }

    /// <summary>"a", "a y b", "a, b y c".</summary>
    internal static string JoinList(IReadOnlyList<string> items) =>
        items.Count == 1 ? items[0] : $"{string.Join(", ", items.Take(items.Count - 1))} y {items[^1]}";

    internal static string Capitalize(string text) => char.ToUpper(text[0], EsAr) + text[1..];
}
