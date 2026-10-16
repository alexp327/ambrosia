using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;

namespace Ambrosia.Api.Features.Backlog;

/// <summary>
/// What the Backlog's Artist, Type, Genre and Recommender chips offer to pick
/// from: every distinct value across the configured user's whole Backlog,
/// whatever the list is filtered to, so a value is never missing from the
/// picker because another chip hid it or it sits on another page. The Reviews
/// list's picker values are the same thing for Reviews. ADR-0011.
/// </summary>
public sealed record ListBacklogPickerValues : IQuery<BacklogPickerValuesResponse>;

/// <summary>
/// Each list in the order the list sorts that field: ignoring case, keeping a
/// leading "The". Recommenders are exactly as typed, and the empty one is left
/// out because "none" is the picker's own option. Types are as a row shows
/// them ("Mixtape", not "Mixtape/Street"), and a Project with no type or no
/// genres offers nothing.
/// </summary>
public sealed record BacklogPickerValuesResponse(
    IReadOnlyList<string> Artists,
    IReadOnlyList<string> Types,
    IReadOnlyList<string> Genres,
    IReadOnlyList<string> Recommenders);

internal sealed class BacklogEntriesToPickFrom : Specification<BacklogEntry>
{
    public BacklogEntriesToPickFrom(Guid userId)
    {
        Query.Where(e => e.UserId == userId);

        // The artist, type and genres are the Project's.
        Query.Include(e => e.Project);

        Query.AsNoTracking();
    }
}

public sealed class ListBacklogPickerValuesHandler(
    IBacklogRepository backlog,
    AmbrosiaOptions options) : IHandler<ListBacklogPickerValues, BacklogPickerValuesResponse>
{
    public async Task<Result<BacklogPickerValuesResponse>> HandleAsync(
        ListBacklogPickerValues request,
        CancellationToken cancellationToken)
    {
        // Whole entries, distinct in memory: projection specifications are
        // forbidden (ADR-0007), and one user's Backlog is a few hundred rows.
        var entries = await backlog.ListAsync(new BacklogEntriesToPickFrom(options.UserId), cancellationToken);

        return new BacklogPickerValuesResponse(
            InListOrder(entries.Select(entry => entry.Project.Artist)),
            InListOrder(entries.Select(entry => entry.Project.DisplayType).OfType<string>()),
            InListOrder(entries.SelectMany(entry => entry.Project.Genres)),
            InListOrder(entries.Select(entry => entry.Recommender).Where(recommender => recommender.Length > 0)));
    }

    /// <summary>Ties on case are broken ordinally, so the order is the same every time.</summary>
    private static string[] InListOrder(IEnumerable<string> values) =>
    [
        .. values
            .Distinct(StringComparer.Ordinal)
            .OrderBy(value => value.ToLowerInvariant(), StringComparer.Ordinal)
            .ThenBy(value => value, StringComparer.Ordinal),
    ];
}
