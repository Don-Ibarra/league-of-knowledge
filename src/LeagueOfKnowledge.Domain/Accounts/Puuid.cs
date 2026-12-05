using System.Security.Cryptography;
using System.Text;
using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Accounts;

/// <summary>Identificador global de un jugador en Riot (78 caracteres).</summary>
public sealed record Puuid
{
    public const int Length = 78;

    public Puuid(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length != Length)
        {
            throw new DomainValidationException("Puuid.Invalido", $"El PUUID debe tener {Length} caracteres.");
        }

        Value = value;
    }

    public string Value { get; }

    public override string ToString() => Value;
}

/// <summary>
/// SHA-256 del PUUID en hexadecimal. Los participantes de las partidas se guardan así (ADR-008):
/// permite reconocer a la cuenta analizada sin almacenar el PUUID de terceros.
/// </summary>
public sealed record PuuidHash
{
    public PuuidHash(string value)
    {
        if (value.Length != 64 || !value.All(char.IsAsciiHexDigitLower))
        {
            throw new DomainValidationException("PuuidHash.Invalido", "El hash del PUUID debe ser SHA-256 en hexadecimal en minúsculas.");
        }

        Value = value;
    }

    public string Value { get; }

    public static PuuidHash From(Puuid puuid) =>
        new(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(puuid.Value))));

    public override string ToString() => Value;
}
