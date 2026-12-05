using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Accounts;

/// <summary>
/// Riot ID visible (<c>gameName#tagLine</c>). El nombre admite espacios internos
/// (ej. <c>DON IBARRA#TAXI</c>, spike S-01); el tag no. Ninguno contiene <c>#</c>.
/// </summary>
public sealed record RiotId
{
    public RiotId(string gameName, string tagLine)
    {
        if (gameName.Length is < 3 or > 16 || gameName.Contains('#') || gameName.Trim() != gameName)
        {
            throw new DomainValidationException(
                "RiotId.NombreInvalido",
                "El nombre del Riot ID debe tener entre 3 y 16 caracteres, sin '#' ni espacios al principio o al final.");
        }

        if (tagLine.Length is < 3 or > 5 || tagLine.Contains('#') || tagLine.Any(char.IsWhiteSpace))
        {
            throw new DomainValidationException(
                "RiotId.TagInvalido",
                "El tag del Riot ID debe tener entre 3 y 5 caracteres, sin '#' ni espacios.");
        }

        GameName = gameName;
        TagLine = tagLine;
    }

    public string GameName { get; }

    public string TagLine { get; }

    public static RiotId Parse(string value)
    {
        var separator = value.LastIndexOf('#');
        if (separator <= 0 || separator == value.Length - 1)
        {
            throw new DomainValidationException("RiotId.FormatoInvalido", "El Riot ID debe tener el formato nombre#tag.");
        }

        return new RiotId(value[..separator], value[(separator + 1)..]);
    }

    public override string ToString() => $"{GameName}#{TagLine}";
}
