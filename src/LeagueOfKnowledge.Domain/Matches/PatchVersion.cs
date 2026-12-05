using System.Globalization;
using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Matches;

/// <summary>Parche del juego normalizado a mayor.menor (<c>gameVersion "15.23.456.7890"</c> → <c>15.23</c>).</summary>
public sealed record PatchVersion : IComparable<PatchVersion>
{
    public PatchVersion(int major, int minor)
    {
        if (major < 0 || minor < 0)
        {
            throw new DomainValidationException("PatchVersion.Invalido", "El parche no puede tener componentes negativos.");
        }

        Major = major;
        Minor = minor;
    }

    public int Major { get; }

    public int Minor { get; }

    public static PatchVersion Parse(string gameVersion)
    {
        var parts = gameVersion.Split('.');
        if (parts.Length < 2
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor))
        {
            throw new DomainValidationException("PatchVersion.Invalido", $"'{gameVersion}' no es una versión de juego válida.");
        }

        return new PatchVersion(major, minor);
    }

    public int CompareTo(PatchVersion? other) =>
        other is null ? 1 : (Major, Minor).CompareTo((other.Major, other.Minor));

    public static bool operator <(PatchVersion left, PatchVersion right) => left.CompareTo(right) < 0;

    public static bool operator >(PatchVersion left, PatchVersion right) => left.CompareTo(right) > 0;

    public static bool operator <=(PatchVersion left, PatchVersion right) => left.CompareTo(right) <= 0;

    public static bool operator >=(PatchVersion left, PatchVersion right) => left.CompareTo(right) >= 0;

    public override string ToString() => $"{Major}.{Minor}";
}
