using System.Text;

namespace Ambrosia.Api.Catalog;

/// <summary>
/// What a reviewer typed, as a MusicBrainz query. Sent bare, MusicBrainz looks
/// for the words in titles only, so an artist's name favours tribute albums
/// over the artist.
///
/// Instead every word must match the artist or the title. That alone finds
/// nothing for a typo, a year or a stray "by", so the title search it replaces
/// is kept as a fallback that ranks well below it. One request, either way.
/// </summary>
internal static class SearchQuery
{
    public static string For(string typed)
    {
        // Punctuation standing alone ("radiohead - in rainbows") is indexed as
        // nothing, so a query requiring it would match nothing.
        string[] words = [.. typed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Where(word => word.EnumerateRunes().Any(Rune.IsLetterOrDigit))];

        // Unless it's all there is: "( )" is an album, and "!!!" is a band.
        if (words.Length == 0)
        {
            return ArtistOrTitle(typed);
        }

        var everyWord = string.Join(" AND ", words.Select(word => $"({ArtistOrTitle(word)})"));

        return $"({everyWord})^10 OR releasegroup:({string.Join(' ', words.Select(Bare))})";
    }

    private static string ArtistOrTitle(string text)
    {
        var quoted = $"\"{text.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";

        return $"artist:{quoted} OR releasegroup:{quoted}";
    }

    /// <summary>
    /// Outside quotes any punctuation may be syntax, and a backslash makes any
    /// of it literal. AND, OR and NOT are operators only in capitals.
    /// </summary>
    private static string Bare(string word)
    {
        var escaped = new StringBuilder();

        foreach (var character in word.ToLowerInvariant())
        {
            if (char.IsAscii(character) && !char.IsAsciiLetterOrDigit(character))
            {
                escaped.Append('\\');
            }

            escaped.Append(character);
        }

        return escaped.ToString();
    }
}
