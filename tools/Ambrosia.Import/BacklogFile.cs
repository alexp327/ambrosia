using System.Globalization;
using Ambrosia.Api.Features.Projects;
using Ambrosia.Api.Models;

namespace Ambrosia.Import;

/// <summary>
/// The "Need to Listen to" sheet, and the two files backlog mode writes. Read
/// as forgivingly as the reviews sheet is (<see cref="SpreadsheetFile"/>) and
/// written as exactly, for the same reason: the developer edits the result and
/// feeds it back in.
///
/// Type, Genre, Year and Date Released are read past. What a Project is comes
/// from the catalogue, never from a sheet. ADR-0001.
/// </summary>
public static class BacklogFile
{
    /// <summary>
    /// The sheet's own columns on the left, then the same matched columns and
    /// near-misses as the reviews files, so rescuing a row works the same way.
    /// </summary>
    public static IReadOnlyList<string> Headers { get; } =
    [
        "artist", "title", "recommender", "priority", "date recommended",
        "musicbrainz id",
        "matched artist", "matched title", "primary type", "secondary types",
        "first release date", "genres",
        "candidates",
    ];

    public static IReadOnlyList<BacklogRow> Read(string text) =>
        [.. Csv.Read(text).Select(RowFrom)];

    public static string Write(IEnumerable<BacklogRow> rows) =>
        Csv.Write(Headers, rows.Select(Fields));

    /// <summary>
    /// Month first, as the sheet writes it, or ISO. Never day-first: the sheet
    /// says 3/1/2026 for the first of March, and a reader that also tried
    /// day-first would silently swap any date with both parts under thirteen.
    /// True with no date for a blank, because blank means none; false for
    /// anything no format explains, which the import reports and skips.
    /// </summary>
    public static bool TryReadDateRecommended(string typed, out DateOnly? date)
    {
        date = null;

        if (string.IsNullOrWhiteSpace(typed))
        {
            return true;
        }

        string[] formats = ["M/d/yyyy", "yyyy-MM-dd"];

        if (!DateOnly.TryParseExact(
                typed.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return false;
        }

        date = parsed;
        return true;
    }

    /// <inheritdoc cref="SpreadsheetFile.With"/>
    public static BacklogRow With(this BacklogRow row, ProjectCandidate candidate) => row with
    {
        MusicBrainzId = candidate.MusicBrainzId,
        Project = new PickedCandidate(
            candidate.MusicBrainzId,
            candidate.Artist,
            candidate.Title,
            candidate.PrimaryType,
            candidate.SecondaryTypes,
            candidate.FirstReleaseDate,
            candidate.Genres),
    };

    private static BacklogRow RowFrom(IReadOnlyDictionary<string, string> fields)
    {
        var musicBrainzId = Guid.TryParse(Value(fields, "musicbrainzid"), out var parsed) ? parsed : (Guid?)null;
        var matchedTitle = Value(fields, "matchedtitle");

        return new BacklogRow
        {
            Artist = Value(fields, "artist"),
            Title = Value(fields, "title"),
            Recommender = Value(fields, "recommender"),
            // The sheet's own triage: "High" is priority, and "Low", blank or
            // anything else is not.
            Priority = Value(fields, "priority").Equals("high", StringComparison.OrdinalIgnoreCase),
            DateRecommended = Value(fields, "daterecommended"),
            MusicBrainzId = musicBrainzId,
            Project = musicBrainzId is { } id && matchedTitle.Length > 0
                ? new PickedCandidate(
                    id,
                    Value(fields, "matchedartist"),
                    matchedTitle,
                    Empty(Value(fields, "primarytype")),
                    List(Value(fields, "secondarytypes")),
                    Empty(Value(fields, "firstreleasedate")),
                    List(Value(fields, "genres")))
                : null,
            Candidates = Value(fields, "candidates"),
        };
    }

    private static IReadOnlyList<string> Fields(BacklogRow row) =>
    [
        row.Artist,
        row.Title,
        row.Recommender,
        row.Priority ? "High" : string.Empty,
        // Written as ISO where it could be read, so the file says what the
        // import will post; left as typed where it could not, so the import
        // can still report it.
        TryReadDateRecommended(row.DateRecommended, out var date) && date is { } day
            ? day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : row.DateRecommended,
        row.MusicBrainzId?.ToString() ?? string.Empty,
        row.Project?.Artist ?? string.Empty,
        row.Project?.Title ?? string.Empty,
        row.Project?.PrimaryType ?? string.Empty,
        string.Join("; ", row.Project?.SecondaryTypes ?? []),
        row.Project?.FirstReleaseDate ?? string.Empty,
        string.Join("; ", row.Project?.Genres ?? []),
        row.Candidates,
    ];

    private static string Value(IReadOnlyDictionary<string, string> fields, string key) =>
        fields.TryGetValue(key, out var value) ? value.Trim() : string.Empty;

    private static string? Empty(string value) => value.Length == 0 ? null : value;

    private static IReadOnlyList<string> List(string value) =>
        value.Length == 0 ? [] : [.. value.Split(';').Select(part => part.Trim()).Where(part => part.Length > 0)];
}
