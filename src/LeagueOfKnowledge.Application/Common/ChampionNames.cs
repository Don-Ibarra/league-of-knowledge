using System.Globalization;
using System.Text;

namespace LeagueOfKnowledge.Application.Common;

/// <summary>Compara nombres de campeón como los escribe una persona: sin distinguir mayúsculas, tildes, espacios ni apóstrofos.</summary>
public static class ChampionNames
{
    public static bool Matches(string? championName, string query) =>
        championName is not null && Normalize(championName) == Normalize(query);

    private static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }

        return builder.ToString();
    }
}
