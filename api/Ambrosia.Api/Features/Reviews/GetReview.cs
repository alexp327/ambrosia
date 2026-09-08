using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>Everything one Review records, for re-reading it.</summary>
public sealed record GetReview(Guid Id) : IQuery<ReviewResponse>;

/// <summary>
/// Scoped by user as well as id. Someone else's Review is not found rather than
/// forbidden: this API has no notion of another user to refuse on behalf of,
/// and saying "forbidden" would disclose that the Review exists.
/// </summary>
internal sealed class ReviewToRead : Specification<Review>
{
    public ReviewToRead(Guid id, Guid userId)
    {
        Query.Where(r => r.Id == id && r.UserId == userId);
        // The screen shows the Project alongside the Review.
        Query.Include(r => r.Project);
        Query.AsNoTracking();
    }
}

public sealed class GetReviewHandler(IReviewRepository reviews, AmbrosiaOptions options)
    : IHandler<GetReview, ReviewResponse>
{
    public async Task<Result<ReviewResponse>> HandleAsync(
        GetReview request,
        CancellationToken cancellationToken)
    {
        var review = await reviews.FirstOrDefaultAsync(
            new ReviewToRead(request.Id, options.UserId), cancellationToken);

        return review is null
            ? ReviewErrors.NotFound
            : ReviewResponse.From(review);
    }
}
