namespace LeagueOfKnowledge.Infrastructure.Ai;

/// <summary>Proveedor de IA (§8.2, §10.7): <c>AI__PROVIDER</c>, <c>AI__APIKEY</c> y <c>AI__MODEL</c>.</summary>
public sealed class AiOptions
{
    public const string SectionName = "AI";
    public const string GeminiProvider = "Gemini";

    public string Provider { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Los nombres de Gemini cambian rápido (spike S-05): el modelo va solo en configuración.</summary>
    public string Model { get; set; } = "gemini-3.5-flash-lite";

    /// <summary>Tope de tokens por respuesta (OWASP API4).</summary>
    public int MaxOutputTokens { get; set; } = 800;

    internal bool IsGeminiConfigured =>
        string.Equals(Provider, GeminiProvider, StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(ApiKey)
        && !string.IsNullOrWhiteSpace(Model);
}
