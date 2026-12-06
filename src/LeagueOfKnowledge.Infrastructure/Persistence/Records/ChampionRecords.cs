namespace LeagueOfKnowledge.Infrastructure.Persistence.Records;

/// <summary>
/// Fila de <c>champions</c>. Se guardan los tags de Data Dragon y no la clase: la clase se resuelve al leer,
/// con los overrides vigentes, para que cambiar un override no obligue a volver a sincronizar el catálogo.
/// </summary>
public sealed class ChampionRecord
{
    public int Id { get; init; }
    public required string Key { get; set; }
    public required string Name { get; set; }
    public required string[] Tags { get; set; }
    public required string ImageUrl { get; set; }

    /// <summary>Versión de Data Dragon de la que salieron los datos.</summary>
    public required string Version { get; set; }
}

/// <summary>Fila de <c>champion_class_overrides</c> (RF-15 CA2). Sin rol, aplica a todos los roles.</summary>
public sealed class ChampionClassOverrideRecord
{
    public int Id { get; init; }
    public int ChampionId { get; init; }
    public string? Role { get; init; }
    public required string Class { get; init; }

    /// <summary>Por qué existe el override, para quien lo mantenga.</summary>
    public string? Reason { get; init; }
}
