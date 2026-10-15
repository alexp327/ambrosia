using Ambrosia.Api.Features.Projects;
using Ambrosia.Api.Models;

namespace Ambrosia.Import;

/// <summary>
/// One line of the "Need to Listen to" sheet: a Project somebody meant to
/// hear, who suggested it, when, and whether it mattered more than the rest.
/// Separate from <see cref="SpreadsheetRow"/> because a Backlog Entry and a
/// Review share almost nothing but the artist and title the rule matches on.
/// </summary>
public sealed record BacklogRow : IMatchableRow<BacklogRow>
{
    public required string Artist { get; init; }

    public required string Title { get; init; }

    /// <summary>Verbatim, "new release" and all: tidying it is the app's job.</summary>
    public string Recommender { get; init; } = string.Empty;

    public bool Priority { get; init; }

    /// <summary>
    /// As typed, not as parsed. A date nobody can read has to survive the trip
    /// through the written files so the import can report the row, rather than
    /// the first pass quietly turning it into "no date".
    /// <see cref="BacklogFile.TryReadDateRecommended"/> says what it means.
    /// </summary>
    public string DateRecommended { get; init; } = string.Empty;

    /// <inheritdoc cref="SpreadsheetRow.MusicBrainzId"/>
    public Guid? MusicBrainzId { get; init; }

    /// <inheritdoc cref="SpreadsheetRow.Project"/>
    public PickedCandidate? Project { get; init; }

    /// <inheritdoc cref="SpreadsheetRow.Candidates"/>
    public string Candidates { get; init; } = string.Empty;

    /// <summary>
    /// Why the import will leave this row behind for its Date Recommended, or
    /// null with the day (none for a blank) when it will take it. One answer
    /// for both passes, so the first pass warns about exactly the rows the
    /// second will skip. "The future" is judged in UTC, as the API judges it,
    /// so a date it would refuse is reported here rather than failing there.
    /// </summary>
    public string? DateRecommendedProblem(DateOnly today, out DateOnly? date)
    {
        if (!BacklogFile.TryReadDateRecommended(DateRecommended, out date))
        {
            return $"date recommended '{DateRecommended}' is not M/d/yyyy or yyyy-mm-dd";
        }

        return date > today ? $"date recommended '{DateRecommended}' is in the future" : null;
    }

    public string? Problem(DateOnly today) => DateRecommendedProblem(today, out _);

    public BacklogRow Matched(ProjectCandidate candidate) => this.With(candidate);

    public BacklogRow Unmatched(string candidates) => this with { Candidates = candidates };
}
