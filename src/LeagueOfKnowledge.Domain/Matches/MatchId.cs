using System.Text.RegularExpressions;
using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Matches;

/// <summary>Identificador de partida de Match-V5: <c>{PLATAFORMA}_{número}</c>, ej. <c>LA2_1551948729</c>.</summary>
public sealed partial record MatchId
{
    public MatchId(string value)
    {
        if (!Format().IsMatch(value))
        {
            throw new DomainValidationException("MatchId.Invalido", "El id de partida debe tener el formato PLATAFORMA_numero.");
        }

        Value = value;
    }

    public string Value { get; }

    public string Platform => Value[..Value.IndexOf('_')];

    public override string ToString() => Value;

    [GeneratedRegex("^[A-Z0-9]{2,5}_[0-9]+$")]
    private static partial Regex Format();
}
