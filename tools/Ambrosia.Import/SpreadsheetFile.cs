using System.Globalization;
using Ambrosia.Api.Features.Projects;
using Ambrosia.Api.Models;

namespace Ambrosia.Import;

/// <summary>
/// The spreadsheet's columns, and the two files this tool writes. Reading is
/// forgiving — a column that is missing is a value left at its default, because
/// a spreadsheet maintained by hand for years is not a schema — and writing is
/// exact, because the developer edits the result and feeds it back in.
/// </summary>
public static class SpreadsheetFile
{
    /// <summary>
    /// The columns of both written files. The original review is on the left,
    /// what the catalogue said is in the middle, and the identifier the
    /// developer may type by hand is the one column that matters to the second
    /// pass.
    /// </summary>
    public static IReadOnlyList<string> Headers { get; } =
    [
        "artist", "title", "rating", "notes", "highlights", "recommender",
        "date reviewed", "owned physically",
        "musicbrainz id",
        "matched artist", "matched title", "primary type", "secondary types",
        "first release date", "genres",
        "candidates",
    ];

    public static IReadOnlyList<SpreadsheetRow> Read(string text) =>
        [.. Csv.Read(text).Select(RowFrom)];

    public static string Write(IEnumerable<SpreadsheetRow> rows) =>
        Csv.Write(Headers, rows.Select(Fields));

    /// <summary>
    /// A row and what matched it, as the API is posted. Absent where the
    /// developer supplied only an identifier, which the second pass then looks
    /// up for itself.
    /// </summary>
    public static SpreadsheetRow With(this SpreadsheetRow row, ProjectCandidate candidate) => row with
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

    private static SpreadsheetRow RowFrom(IReadOnlyDictionary<string, string> fields)
    {
        var musicBrainzId = Guid.TryParse(Value(fields, "musicbrainzid"), out var parsed) ? parsed : (Guid?)null;
        var matchedTitle = Value(fields, "matchedtitle");

        return new SpreadsheetRow
        {
            Artist = Value(fields, "artist"),
            Title = Value(fields, "title"),
            Rating = int.TryParse(Value(fields, "rating"), out var rating) ? rating : 0,
            Notes = Value(fields, "notes"),
            Highlights = Value(fields, "highlights"),
            Recommender = Value(fields, "recommender"),
            DateReviewed = Date(Value(fields, "datereviewed")),
            // The sheet itself predates the term and says "owns vinyl"; this
            // tool's own files say what the app does.
            OwnedPhysically = Flag(Value(fields, "ownedphysically")) || Flag(Value(fields, "ownsvinyl")),
            // A "redux review" column is read past: marking for redux is
            // putting the Project in the Backlog now, and old flags are not
            // carried over.
            MusicBrainzId = musicBrainzId,
            // Only a row the first pass matched carries metadata; one rescued by
            // hand carries an identifier and nothing else.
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

    private static IReadOnlyList<string> Fields(SpreadsheetRow row) =>
    [
        row.Artist,
        row.Title,
        row.Rating.ToString(CultureInfo.InvariantCulture),
        row.Notes,
        row.Highlights,
        row.Recommender,
        row.DateReviewed?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
        row.OwnedPhysically ? "yes" : "no",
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

    private static bool Flag(string value) =>
        value.Length > 0 && value.ToLowerInvariant() is "yes" or "y" or "true" or "1" or "x";

    /// <summary>
    /// ISO first, then day-first: the spreadsheet was written by a person in the
    /// United Kingdom, and 03/04 there is the third of April. Anything no format
    /// explains is nothing at all, and the row is reported rather than imported
    /// under a date this tool made up.
    /// </summary>
    private static DateOnly? Date(string value)
    {
        string[] formats = ["yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "yyyy/MM/dd"];

        return DateOnly.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : null;
    }
}
