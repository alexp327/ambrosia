using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// What the Artist, Recommender and Type chips offer to pick from: every distinct
/// value across all of the configured user's Reviews, whatever the list is
/// currently filtered to, so a value is never missing from the picker because
/// another chip hid it. ADR-0011.
///
/// Recommenders come from the Backlog too. A Recommender is known when a
/// Project is backlogged, often long before it is reviewed, and a name typed
/// only there should still be offered rather than spelled again — by the
/// Review form, the Backlog modal and the chip alike. One source, so the
/// pickers never disagree.
/// </summary>
public sealed record ListPickerValues : IQuery<PickerValuesResponse>;

/// <summary>
/// Each list in the order the list sorts that field: ignoring case, keeping a
/// leading "The". Recommenders are exactly as typed, so "Bob" and "bob" are two
/// values, and the empty one is left out because "none" is the picker's own
/// option rather than something a reviewer entered. Types are as a row shows
/// them, so an album classified mixtape offers "Mixtape", and a Project with
/// no type offers nothing.
/// </summary>
public sealed record PickerValuesResponse(
    IReadOnlyList<string> Artists,
    IReadOnlyList<string> Recommenders,
    IReadOnlyList<string> Types);

internal sealed class ReviewsToPickFrom : Specification<Review>
{
    public ReviewsToPickFrom(Guid userId)
    {
        Query.Where(r => r.UserId == userId);

        // The artist and type are the Project's, so the Project comes with the Review.
        Query.Include(r => r.Project);

        Query.AsNoTracking();
    }
}

/// <summary>Only the Recommender is read off an entry, so the Project stays behind.</summary>
internal sealed class BacklogToPickFrom : Specification<BacklogEntry>
{
    public BacklogToPickFrom(Guid userId)
    {
        Query.Where(e => e.UserId == userId);
        Query.AsNoTracking();
    }
}

public sealed class ListPickerValuesHandler(
    IReviewRepository reviews,
    IBacklogRepository backlog,
    AmbrosiaOptions options) : IHandler<ListPickerValues, PickerValuesResponse>
{
    public async Task<Result<PickerValuesResponse>> HandleAsync(
        ListPickerValues request,
        CancellationToken cancellationToken)
    {
        // Whole Reviews, distinct in memory: projection specifications are
        // forbidden (ADR-0007), and one user's Reviews are a few hundred rows.
        var found = await reviews.ListAsync(new ReviewsToPickFrom(options.UserId), cancellationToken);
        var entries = await backlog.ListAsync(new BacklogToPickFrom(options.UserId), cancellationToken);

        return new PickerValuesResponse(
            InListOrder(found.Select(review => review.Project.Artist)),
            InListOrder(found
                .Select(review => review.Recommender)
                .Concat(entries.Select(entry => entry.Recommender))
                .Where(recommender => recommender.Length > 0)),
            InListOrder(found.Select(review => review.Project.DisplayType).OfType<string>()));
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
