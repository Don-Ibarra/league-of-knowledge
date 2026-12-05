namespace LeagueOfKnowledge.Domain.Matches;

public enum Role
{
    Top,
    Jungle,
    Mid,
    Bottom,
    Support,
}

public static class Roles
{
    /// <summary>
    /// Traduce el <c>teamPosition</c> de Match-V5. Vacío o desconocido → sin rol: en partidas válidas
    /// no pasa (spike S-03), pero en remakes sí, y esas partidas quedan "no clasificables".
    /// </summary>
    public static Role? FromTeamPosition(string? teamPosition) => teamPosition switch
    {
        "TOP" => Role.Top,
        "JUNGLE" => Role.Jungle,
        "MIDDLE" => Role.Mid,
        "BOTTOM" => Role.Bottom,
        "UTILITY" => Role.Support,
        _ => null,
    };
}

/// <summary>Cola ranked; el valor es el <c>queueId</c> de Riot.</summary>
public enum Queue
{
    Solo = 420,
    Flex = 440,
}

public static class Queues
{
    public static Queue? FromRiotQueueId(int queueId) =>
        Enum.IsDefined(typeof(Queue), queueId) ? (Queue)queueId : null;
}

public enum TeamSide
{
    Blue = 100,
    Red = 200,
}
