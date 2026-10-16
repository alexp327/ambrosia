using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Models;

namespace Ambrosia.Import;

/// <summary>
/// The first pass: ask the catalogue about every row and sort the answers into
/// the ones nobody needs to look at and the ones somebody does. It writes
/// nothing to the application and is safe to run as often as you like — the
/// point of running it early is to learn the real match rate while the plan is
/// still cheap to change.
/// </summary>
public sealed class MatchPass(IProjectCatalog catalog, TextWriter log, TimeProvider time)
{
    public async Task<MatchReport<TRow>> RunAsync<TRow>(
        IReadOnlyList<TRow> rows,
        CancellationToken cancellationToken)
        where TRow : IMatchableRow<TRow>
    {
        var matched = new List<TRow>();
        var unmatched = new List<TRow>();
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

        foreach (var (row, number) in rows.Select((row, index) => (row, index + 1)))
        {
            // A warning, not a verdict: the row is still matched and written
            // out, and the import is what leaves it behind if nobody fixes it.
            if (row.Problem(today) is { } problem)
            {
                await log.WriteLineAsync(
                    $"{number,4}. {row.Artist} — {row.Title}: warning, {problem}; the import will skip it unless it is fixed.");
            }

            var found = await catalog.SearchAsync($"{row.Artist} {row.Title}", cancellationToken);

            if (!found.IsSuccess)
            {
                // An outage is not a failed match: the row is reported so that
                // re-running the pass picks it up, rather than dropped quietly.
                unmatched.Add(row.Unmatched("The catalogue could not be reached."));
                await log.WriteLineAsync($"{number,4}. {row.Artist} — {row.Title}: search failed.");
                continue;
            }

            var match = MatchRule.Match(row, found.Value);

            if (match is null)
            {
                unmatched.Add(row.Unmatched(Describe(found.Value)));
                await log.WriteLineAsync($"{number,4}. {row.Artist} — {row.Title}: no confident match.");
                continue;
            }

            matched.Add(row.Matched(match));
        }

        return new MatchReport<TRow>(matched, unmatched);
    }

    /// <summary>
    /// The near-misses, written for a person to read: enough to recognise the
    /// right release and paste its identifier, without opening the website for
    /// every row.
    /// </summary>
    private static string Describe(IReadOnlyList<ProjectCandidate> candidates) =>
        candidates.Count == 0
            ? "Nothing matched."
            : string.Join(
                " | ",
                candidates.Take(5).Select(candidate =>
                    $"{candidate.Score}: {candidate.Artist} — {candidate.Title} "
                    + $"({candidate.FirstReleaseDate ?? "no date"}) {candidate.MusicBrainzId}"));
}

public sealed record MatchReport<TRow>(
    IReadOnlyList<TRow> Matched,
    IReadOnlyList<TRow> Unmatched);
