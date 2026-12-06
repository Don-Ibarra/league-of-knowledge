using LeagueOfKnowledge.Domain.Accounts;

namespace LeagueOfKnowledge.Infrastructure.Riot;

/// <summary>
/// Configuración de la API de Riot (§8.2, §10.1). Se completa con <c>RIOT__APIKEY</c> y <c>RIOT__REGIONALROUTE</c>.
/// Los hosts salen de acá y de enums cerrados, nunca de input del usuario (OWASP API7).
/// </summary>
public sealed class RiotOptions
{
    public const string SectionName = "Riot";

    /// <summary>Rutas regionales válidas de Account-V1 y Match-V5.</summary>
    public static readonly IReadOnlySet<string> RegionalRoutes = new HashSet<string>(StringComparer.Ordinal)
    {
        "americas", "asia", "europe", "sea",
    };

    /// <summary>Vacía es válido: sin clave la app funciona con el seed de demo y Riot responde 401/403.</summary>
    public string ApiKey { get; set; } = string.Empty;

    public string RegionalRoute { get; set; } = "americas";

    /// <summary>Para apuntar a un doble de Riot en los tests. Sin valor, <c>https://{RegionalRoute}.api.riotgames.com</c>.</summary>
    public Uri? RegionalBaseUrl { get; set; }

    /// <summary>Para apuntar a un doble de Riot en los tests. Sin valor, <c>https://{plataforma}.api.riotgames.com</c>.</summary>
    public Uri? PlatformBaseUrl { get; set; }

    /// <summary>Cloudflare rechaza con <c>403</c> (error 1010) el <c>User-Agent</c> por defecto de algunas librerías (spikes).</summary>
    public string UserAgent { get; set; } = "LeagueOfKnowledge/1.0 (+https://github.com/Don-Ibarra/league-of-knowledge)";

    /// <summary>Ventana corta de la clave personal: 20 pedidos por segundo.</summary>
    public int ShortWindowLimit { get; set; } = 20;

    public TimeSpan ShortWindow { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>La clave admite 100 cada 2 minutos; se deja margen (spike S-04: 95/120 s sin <c>429</c>).</summary>
    public int LongWindowLimit { get; set; } = 90;

    public TimeSpan LongWindow { get; set; } = TimeSpan.FromSeconds(120);

    /// <summary>Reintentos ante <c>429</c> respetando <c>Retry-After</c>, antes de dar a Riot por no disponible.</summary>
    public int MaxRateLimitedRetries { get; set; } = 3;

    /// <summary>Reintentos exponenciales ante <c>5xx</c>, timeouts o errores de red (§10.1: máximo 3).</summary>
    public int MaxTransientRetries { get; set; } = 3;

    public TimeSpan TransientRetryBaseDelay { get; set; } = TimeSpan.FromSeconds(1);

    public TimeSpan AttemptTimeout { get; set; } = TimeSpan.FromSeconds(15);

    internal Uri RegionalBase => RegionalBaseUrl ?? new Uri($"https://{RegionalRoute}.api.riotgames.com");

    // El host de plataforma sale del enum cerrado: `Platform.LA2` → `la2.api.riotgames.com`.
    internal Uri PlatformBase(Platform platform) =>
        PlatformBaseUrl ?? new Uri($"https://{platform.ToString().ToLowerInvariant()}.api.riotgames.com");
}
