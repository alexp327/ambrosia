using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// Every Review the configured user has written. Deliberately unpaged: the
/// whole list in one response, filtered in the browser. At a few hundred
/// Reviews the payload is small and every alternative buys nothing until the
/// app is in daily use.
///
/// The request carries no user identifier. Identity comes from configuration in
/// the handler, so there is no shape in which a client could supply one.
/// </summary>
public sealed record ListReviews : IQuery<IReadOnlyList<ReviewResponse>>;

internal sealed class ReviewsForUser : Specification<Review>
{
    public ReviewsForUser(Guid userId)
    {
        Query.Where(r => r.UserId == userId);
        // The list screen shows artist, title and year on every row, so the
        // Project comes with the Review rather than in a request per row.
        Query.Include(r => r.Project);
        Query.OrderByDescending(r => r.DateReviewed);
        Query.AsNoTracking();
    }
}

public sealed class ListReviewsHandler(IReviewRepository reviews, AmbrosiaOptions options)
    : IHandler<ListReviews, IReadOnlyList<ReviewResponse>>
{
    public async Task<Result<IReadOnlyList<ReviewResponse>>> HandleAsync(
        ListReviews request,
        CancellationToken cancellationToken)
    {
        var found = await reviews.ListAsync(new ReviewsForUser(options.UserId), cancellationToken);

        return found.Select(review => ReviewResponse.From(review)).ToArray();
    }
}
