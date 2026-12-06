using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Champions;

/// <summary>
/// Corrección manual de la clase de un campeón (tabla <c>champion_class_overrides</c>, RF-15 CA2).
/// Con <see cref="Role"/> aplica solo en ese rol: Brand en soporte es un soporte, en mid sigue siendo mago.
/// </summary>
public sealed record ChampionClassOverride(int ChampionId, Role? Role, ChampionClass Class);

/// <summary>Resuelve la clase con que se jugó un campeón: override del rol, después override general, después primer tag.</summary>
public sealed class ChampionClassCatalog
{
    private readonly Dictionary<int, Champion> _champions;
    private readonly Dictionary<(int ChampionId, Role? Role), ChampionClass> _overrides;

    public ChampionClassCatalog(IEnumerable<Champion> champions, IEnumerable<ChampionClassOverride> overrides)
    {
        _champions = champions.ToDictionary(c => c.Id);
        _overrides = [];
        foreach (var classOverride in overrides)
        {
            if (!_overrides.TryAdd((classOverride.ChampionId, classOverride.Role), classOverride.Class))
            {
                throw new DomainValidationException(
                    "ChampionClassCatalog.OverrideDuplicado",
                    $"Hay más de un override para el campeón {classOverride.ChampionId} en el rol {classOverride.Role?.ToString() ?? "(todos)"}.");
            }
        }
    }

    public static ChampionClassCatalog Empty { get; } = new([], []);

    /// <summary>Nombre visible (es_AR) del campeón, o null si no está en el catálogo.</summary>
    public string? NameOf(int championId) => _champions.TryGetValue(championId, out var champion) ? champion.Name : null;

    public ChampionClass? ClassOf(int championId, Role role) =>
        _overrides.TryGetValue((championId, role), out var byRole) ? byRole
        : _overrides.TryGetValue((championId, null), out var general) ? general
        : _champions.TryGetValue(championId, out var champion) ? champion.Class
        : null;
}
