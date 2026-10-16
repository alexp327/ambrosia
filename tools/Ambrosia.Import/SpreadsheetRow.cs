using Ambrosia.Api.Features.Projects;
using Ambrosia.Api.Models;

namespace Ambrosia.Import;

/// <summary>
/// One line of the exported spreadsheet: everything the reviewer authored, plus
/// the two strings that have to be turned into a Project — the artist and title
/// they typed. Those two are all the matching rule ever sees.
/// </summary>
public sealed record SpreadsheetRow : IMatchableRow<SpreadsheetRow>
{
    public required string Artist { get; init; }

    public required string Title { get; init; }

    public int Rating { get; init; }

    public string Notes { get; init; } = string.Empty;

    public string Highlights { get; init; } = string.Empty;

    public string Recommender { get; init; } = string.Empty;

    /// <summary>
    /// Null where the column was empty or held something no date format
    /// explains. Not quietly turned into a date: a row nobody can date is
    /// reported and left behind, rather than imported as the year 1.
    /// </summary>
    public DateOnly? DateReviewed { get; init; }

    public bool OwnedPhysically { get; init; }

    /// <summary>
    /// Empty until the matching rule fills it in, or until the developer types
    /// one by hand into the unmatched file. A row without one is never imported:
    /// a wrong match silently corrupts a collection, and a missing one does not.
    /// </summary>
    public Guid? MusicBrainzId { get; init; }

    /// <summary>
    /// What the catalogue said about the matched release, carried through the
    /// files so the second pass does not have to ask again. Absent on a row the
    /// developer rescued by hand, which is why the second pass can still look
    /// one up.
    ///
    /// The API's own request record, not a copy of it: this tool references the
    /// API project already, and a second declaration of the same seven fields
    /// would be a second place for the contract to drift.
    /// </summary>
    public PickedCandidate? Project { get; init; }

    /// <summary>
    /// Why a row was left behind, and what it nearly matched. Written for a
    /// person to read, so that rescuing a row is a matter of pasting an
    /// identifier next to the candidate they recognise.
    /// </summary>
    public string Candidates { get; init; } = string.Empty;

    /// <summary>
    /// Nothing to warn about at match time: an undated row is already
    /// reported when the sheet is read, and skipped at import.
    /// </summary>
    public string? Problem(DateOnly today) => null;

    public SpreadsheetRow Matched(ProjectCandidate candidate) => this.With(candidate);

    public SpreadsheetRow Unmatched(string candidates) => this with { Candidates = candidates };
}
