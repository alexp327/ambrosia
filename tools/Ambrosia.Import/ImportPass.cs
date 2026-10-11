using System.Net;
using System.Net.Http.Json;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Features.Projects;

namespace Ambrosia.Import;

/// <summary>
/// The second pass: post every row that has an identifier, and say what
/// happened to the ones that do not. It writes through the HTTP API rather than
/// the database, so there is exactly one write path into the data — already
/// covered by the API's own tests — instead of a second one that could drift
/// from it.
///
/// Safe to run more than once. A Project's identifier is unique and a user holds
/// at most one Review per Project, so a row already imported comes back as a
/// conflict, which is counted as "already present" rather than treated as a
/// failure. A partial run is therefore resumable with no deduplication logic.
/// </summary>
public sealed class ImportPass(HttpClient api, IProjectCatalog catalog, TextWriter log)
{
    public async Task<ImportReport> RunAsync(
        IReadOnlyList<SpreadsheetRow> rows,
        CancellationToken cancellationToken)
    {
        var report = new ImportReport();

        foreach (var (row, number) in rows.Select((row, index) => (row, index + 1)))
        {
            // A row nobody can date is not imported under a date this tool made
            // up: it is reported, like every other row left behind.
            if (row.DateReviewed is not { } dateReviewed)
            {
                report.Skipped++;
                await log.WriteLineAsync(
                    $"{number,4}. {row.Artist} — {row.Title}: skipped, no readable date reviewed.");
                continue;
            }

            var project = await ProjectFor(row, cancellationToken);

            if (project is null)
            {
                // Never guessed at: a row without an identifier the developer
                // confirmed is left behind on purpose. ADR-0001.
                report.Skipped++;
                await log.WriteLineAsync($"{number,4}. {row.Artist} — {row.Title}: skipped, no identifier.");
                continue;
            }

            var response = await api.PostAsJsonAsync(
                "/api/reviews", Body(row, project, dateReviewed), cancellationToken);

            switch (response.StatusCode)
            {
                case HttpStatusCode.Created:
                    report.Imported++;
                    break;
                case HttpStatusCode.Conflict:
                    report.AlreadyPresent++;
                    break;
                default:
                    report.Failed++;
                    await log.WriteLineAsync(
                        $"{number,4}. {row.Artist} — {row.Title}: {(int)response.StatusCode} "
                        + await response.Content.ReadAsStringAsync(cancellationToken));
                    break;
            }
        }

        return report;
    }

    /// <summary>
    /// What the first pass matched, or a lookup for a row the developer rescued
    /// by hand — those carry an identifier and nothing else, because typing one
    /// in from the website is all the rescue path asks of them.
    /// </summary>
    private async Task<PickedCandidate?> ProjectFor(SpreadsheetRow row, CancellationToken cancellationToken)
    {
        if (row.Project is { } known)
        {
            return known;
        }

        if (row.MusicBrainzId is not { } id)
        {
            return null;
        }

        var found = await catalog.LookupAsync(id, cancellationToken);

        if (!found.IsSuccess || found.Value is null)
        {
            await log.WriteLineAsync($"      {id}: the catalogue has no such release-group.");
            return null;
        }

        var candidate = found.Value;

        return new PickedCandidate(
            candidate.MusicBrainzId,
            candidate.Artist,
            candidate.Title,
            candidate.PrimaryType,
            candidate.SecondaryTypes,
            candidate.FirstReleaseDate,
            candidate.Genres);
    }

    private static object Body(SpreadsheetRow row, PickedCandidate project, DateOnly dateReviewed) => new
    {
        project,
        rating = row.Rating,
        notes = row.Notes,
        highlights = row.Highlights,
        recommender = row.Recommender,
        dateReviewed = dateReviewed.ToString("yyyy-MM-dd"),
        ownedPhysically = row.OwnedPhysically,
        needsReduxReview = row.NeedsReduxReview,
    };
}

/// <summary>
/// How far the import got. "Already present" is the number that makes a re-run
/// legible: it is what a resumed run reports for everything it did last time.
/// </summary>
public sealed class ImportReport
{
    public int Imported { get; set; }

    public int AlreadyPresent { get; set; }

    public int Skipped { get; set; }

    public int Failed { get; set; }

    public override string ToString() =>
        $"{Imported} imported, {AlreadyPresent} already present, {Skipped} skipped, {Failed} failed.";
}
