using System.Globalization;
using System.Text;
using Ambrosia.Api.Models;

namespace Ambrosia.Import;

/// <summary>
/// Whether a spreadsheet row can be matched to a release without a person
/// looking at it. A pure function over a row and the candidates a search
/// returned, deliberately separated from every file and every request, so the
/// one piece of judgment in this tool can be tested without any infrastructure.
///
/// The rule is deliberately strict. An unmatched row costs a minute of the
/// developer's attention; a wrongly matched one silently puts somebody else's
/// album in the collection, and nothing later would catch it.
/// </summary>
public static class MatchRule
{
    /// <summary>
    /// The catalogue's own confidence, out of 100. Below this the title itself
    /// is in doubt, whatever the artist says.
    /// </summary>
    public const int MinimumScore = 95;

    /// <summary>
    /// The single candidate this row is certainly about, or null if a person
    /// should look. Null covers three different doubts on purpose: nothing
    /// scored highly enough, nothing was by the right artist, or two candidates
    /// are equally good and choosing between them would be a guess.
    /// </summary>
    public static ProjectCandidate? Match(SpreadsheetRow row, IReadOnlyList<ProjectCandidate> candidates)
    {
        var plausible = candidates
            .Where(candidate => candidate.Score >= MinimumScore)
            .Where(candidate => SameArtist(candidate.Artist, row.Artist))
            .OrderByDescending(candidate => candidate.Score)
            .ToArray();

        if (plausible.Length == 0)
        {
            return null;
        }

        // A tie is the catalogue saying it cannot tell these apart either —
        // usually a reissue under its own release-group. Guessing here is how a
        // collection quietly gains the wrong record.
        var best = plausible[0];
        var tied = plausible.Count(candidate => candidate.Score == best.Score) > 1;

        return tied ? null : best;
    }

    /// <summary>
    /// The spec's rule is that "the artist string also matches". Artist names in
    /// a spreadsheet were typed by a person over several years, so case, accents
    /// and punctuation drift — those are the same string typed on two keyboards,
    /// and comparing them literally would cost attention for nothing.
    ///
    /// Nothing that changes the words is normalised away. Dropping a leading
    /// "the" would make "The Verve" and "Verve" the same artist, and a rule that
    /// can be wrong about that is not worth the minute it saves. Story 22: a
    /// wrong match must never silently corrupt the collection.
    /// </summary>
    private static bool SameArtist(string candidate, string row) =>
        Normalise(candidate) == Normalise(row);

    private static string Normalise(string value)
    {
        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var kept = new StringBuilder(decomposed.Length);

        foreach (var character in decomposed)
        {
            // Accents are dropped rather than compared: "Beyoncé" and "Beyonce"
            // are the same artist typed by the same person on two keyboards.
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                kept.Append(character);
            }
            else if (char.IsWhiteSpace(character) && kept.Length > 0 && kept[^1] != ' ')
            {
                kept.Append(' ');
            }
        }

        return kept.ToString().Trim();
    }
}
