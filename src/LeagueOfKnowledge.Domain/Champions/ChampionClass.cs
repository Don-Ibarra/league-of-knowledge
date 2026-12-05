namespace LeagueOfKnowledge.Domain.Champions;

/// <summary>Tag primario de Data Dragon.</summary>
public enum ChampionClass
{
    Fighter,
    Mage,
    Assassin,
    Tank,
    Marksman,
    Support,
}

public static class ChampionClasses
{
    public static ChampionClass? FromDataDragonTag(string tag) =>
        Enum.TryParse<ChampionClass>(tag, ignoreCase: false, out var championClass)
        && Enum.IsDefined(championClass)
            ? championClass
            : null;
}
