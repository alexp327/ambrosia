using Ambrosia.Api.Models;

namespace Ambrosia.Import;

/// <summary>
/// What the matching rule and the first pass need from a row, whichever sheet
/// it came from: the artist and title somebody typed, and a way to say what
/// the catalogue answered. Both kinds of import share one rule and one pass, so
/// a Backlog row is never matched more loosely than a Review row was.
/// </summary>
public interface IMatchableRow
{
    string Artist { get; }

    string Title { get; }

    /// <summary>
    /// What the import will refuse about this row whatever it matches, said at
    /// match time while the sheet is still open to fix it. Null when nothing.
    /// </summary>
    string? Problem(DateOnly today);
}

/// <inheritdoc cref="IMatchableRow"/>
public interface IMatchableRow<TRow> : IMatchableRow
    where TRow : IMatchableRow<TRow>
{
    /// <summary>The row, carrying the candidate the rule was certain about.</summary>
    TRow Matched(ProjectCandidate candidate);

    /// <summary>The row, carrying why it was left for a person.</summary>
    TRow Unmatched(string candidates);
}
