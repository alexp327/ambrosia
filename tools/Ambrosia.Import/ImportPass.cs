using System.Globalization;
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
/// The same holds for the Backlog: a Project is in it at most once.
/// </summary>
public sealed class ImportPass(HttpClient api, IProjectCatalog catalog, TextWriter log, TimeProvider? time = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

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

            var project = await ProjectFor(row.MusicBrainzId, row.Project, cancellationToken);

            if (project is null)
            {
                // Never guessed at: a row without an identifier the developer
                // confirmed is left behind on purpose. ADR-0001.
                report.Skipped++;
                await log.WriteLineAsync($"{number,4}. {row.Artist} — {row.Title}: skipped, no identifier.");
                continue;
            }

            await PostAsync(
                report, $"{number,4}. {row.Artist} — {row.Title}",
                "/api/reviews", Body(row, project, dateReviewed), cancellationToken);
        }

        return report;
    }

    /// <summary>
    /// Backlog mode: every row with an identifier becomes a Backlog Entry,
    /// with its Recommender, Priority and Date Recommended. A Date Recommended
    /// nobody can read, or one in the future, is reported and the row left
    /// behind — never dropped to "none" and never sent to be refused.
    /// </summary>
    public async Task<ImportReport> RunAsync(
        IReadOnlyList<BacklogRow> rows,
        CancellationToken cancellationToken)
    {
        var report = new ImportReport();
        // UTC, as the API judges "the future": a date the API would refuse is
        // reported here rather than counted as a failure there.
        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);

        foreach (var (row, number) in rows.Select((row, index) => (row, index + 1)))
        {
            var label = $"{number,4}. {row.Artist} — {row.Title}";

            if (!BacklogFile.TryReadDateRecommended(row.DateRecommended, out var dateRecommended))
            {
                report.Skipped++;
                await log.WriteLineAsync(
                    $"{label}: skipped, date recommended '{row.DateRecommended}' is not M/d/yyyy or yyyy-mm-dd.");
                continue;
            }

            if (dateRecommended > today)
            {
                report.Skipped++;
                await log.WriteLineAsync($"{label}: skipped, date recommended '{row.DateRecommended}' is in the future.");
                continue;
            }

            var project = await ProjectFor(row.MusicBrainzId, row.Project, cancellationToken);

            if (project is null)
            {
                report.Skipped++;
                await log.WriteLineAsync($"{label}: skipped, no identifier.");
                continue;
            }

            await PostAsync(report, label, "/api/backlog", Body(row, project, dateRecommended), cancellationToken);
        }

        return report;
    }

    /// <summary>
    /// 201 is imported and 409 is already there, which is what a re-run
    /// expects. Anything else is a failure, logged with what the API said.
    /// </summary>
    private async Task PostAsync(
        ImportReport report,
        string label,
        string path,
        object body,
        CancellationToken cancellationToken)
    {
        var response = await api.PostAsJsonAsync(path, body, cancellationToken);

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
                    $"{label}: {(int)response.StatusCode} "
                    + await response.Content.ReadAsStringAsync(cancellationToken));
                break;
        }
    }

    /// <summary>
    /// What the first pass matched, or a lookup for a row the developer rescued
    /// by hand — those carry an identifier and nothing else, because typing one
    /// in from the website is all the rescue path asks of them.
    /// </summary>
    private async Task<PickedCandidate?> ProjectFor(
        Guid? musicBrainzId,
        PickedCandidate? matched,
        CancellationToken cancellationToken)
    {
        if (matched is { } known)
        {
            return known;
        }

        if (musicBrainzId is not { } id)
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
    };

    private static object Body(BacklogRow row, PickedCandidate project, DateOnly? dateRecommended) => new
    {
        project,
        recommender = row.Recommender.Length == 0 ? null : row.Recommender,
        priority = row.Priority,
        dateRecommended = dateRecommended?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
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
