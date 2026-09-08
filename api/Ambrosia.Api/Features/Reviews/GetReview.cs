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
internal sealed class ReviewByIdForUser : Specification<Review>
{
    public ReviewByIdForUser(Guid id, Guid userId, bool withProject = true, bool tracked = false)
    {
        Query.Where(r => r.Id == id && r.UserId == userId);

        if (withProject)
        {
            Query.Include(r => r.Project);
        }

        if (!tracked)
        {
            Query.AsNoTracking();
        }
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
            new ReviewByIdForUser(request.Id, options.UserId), cancellationToken);

        return review is null
            ? ReviewErrors.NotFound
            : ReviewResponse.From(review);
    }
}
