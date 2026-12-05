using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Champions;

/// <summary>
/// Campeón del catálogo de Data Dragon (RF-15). Su clase es el primer tag, salvo que haya un override
/// configurado (tabla <c>ChampionClassOverride</c>) para corregir casos puntuales.
/// </summary>
public sealed class Champion
{
    public Champion(int id, string key, string name, IReadOnlyList<string> tags, string imageUrl, ChampionClass? classOverride = null)
    {
        if (id <= 0)
        {
            throw new DomainValidationException("Champion.Id", "El id de campeón debe ser positivo.");
        }

        if (tags.Count == 0)
        {
            throw new DomainValidationException("Champion.SinTags", $"El campeón {name} no tiene tags de Data Dragon.");
        }

        Class = classOverride
            ?? ChampionClasses.FromDataDragonTag(tags[0])
            ?? throw new DomainValidationException(
                "Champion.ClaseDesconocida",
                $"El primer tag de {name} ('{tags[0]}') no es una clase conocida; configurá un override.");

        Id = id;
        Key = key;
        Name = name;
        Tags = [.. tags];
        ImageUrl = imageUrl;
        ClassOverride = classOverride;
    }

    public int Id { get; }

    public string Key { get; }

    public string Name { get; }

    public IReadOnlyList<string> Tags { get; }

    public string ImageUrl { get; }

    public ChampionClass? ClassOverride { get; }

    public ChampionClass Class { get; }

    public Champion WithClassOverride(ChampionClass? classOverride) => new(Id, Key, Name, Tags, ImageUrl, classOverride);
}
