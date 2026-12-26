using System.Text;
using Ambrosia.Api.Models;

namespace Ambrosia.Api.Catalog;

/// <summary>
/// Puts the album somebody meant above its lookalikes. MusicBrainz scores a
/// tribute or a namesake as highly as the original; what tells them apart is
/// how many times each was released. Rumours has 83 releases and its tributes
/// have one or two.
/// </summary>
internal static class SearchRanking
{
    /// <summary>
    /// Exact artist and title first, in either order; then an exact artist or an
    /// exact title; each with the most released first. Everything else keeps the
    /// order it came in, because a count says nothing about a loose match.
    /// </summary>
    public static IEnumerable<ProjectCandidate> Rank(
        string typed,
        IEnumerable<(ProjectCandidate Candidate, int ReleaseCount)> found)
    {
        var search = Key(typed);

        // OrderBy is stable, which is what keeps the last group in order.
        return found
            .Select(result => (result.Candidate, result.ReleaseCount, Closeness: ClosenessOf(result.Candidate, search)))
            .OrderBy(result => result.Closeness)
            .ThenByDescending(result => result.Closeness == Closeness.Loose ? 0 : result.ReleaseCount)
            .Select(result => result.Candidate);
    }

    private enum Closeness
    {
        ArtistAndTitle,
        ArtistOrTitle,
        Loose,
    }

    private static Closeness ClosenessOf(ProjectCandidate candidate, string search)
    {
        var artist = Key(candidate.Artist);
        var title = Key(candidate.Title);

        if (search == artist + title || search == title + artist)
        {
            return Closeness.ArtistAndTitle;
        }

        return search == artist || search == title ? Closeness.ArtistOrTitle : Closeness.Loose;
    }

    /// <summary>
    /// Text as it is compared: letters and digits only, without case, accents,
    /// spaces or the word "the". So "sigur ros" is Sigur Rós, "acdc" is AC/DC
    /// and "maad city" is m.A.A.d city.
    ///
    /// Where that leaves nothing ("( )", "÷", The The) the text itself is
    /// compared, or the title would look like no title at all and match every
    /// search for its artist.
    /// </summary>
    private static string Key(string text)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var key = string.Concat(words.Select(Plain).Where(word => word != "the"));

        return key.Length > 0 ? key : string.Concat(words).ToLowerInvariant();
    }

    /// <summary>Decomposed, so an accent is a mark of its own and drops out with the punctuation.</summary>
    private static string Plain(string word) => string.Concat(word
        .Normalize(NormalizationForm.FormKD)
        .EnumerateRunes()
        .Where(Rune.IsLetterOrDigit)
        .Select(rune => Rune.ToLowerInvariant(rune)));
}
