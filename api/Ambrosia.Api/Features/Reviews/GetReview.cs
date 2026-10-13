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

/// <summary>
/// Whether the reviewer has the Project in their Backlog: what the screen
/// offers to add or remove. ADR-0012.
/// </summary>
internal sealed class BacklogEntryOfRead : Specification<BacklogEntry>
{
    public BacklogEntryOfRead(Guid projectId, Guid userId)
    {
        Query.Where(e => e.UserId == userId && e.ProjectId == projectId);
        Query.AsNoTracking();
    }
}

public sealed class GetReviewHandler(
    IReviewRepository reviews,
    IBacklogRepository backlog,
    AmbrosiaOptions options) : IHandler<GetReview, ReviewResponse>
{
    public async Task<Result<ReviewResponse>> HandleAsync(
        GetReview request,
        CancellationToken cancellationToken)
    {
        var review = await reviews.FirstOrDefaultAsync(
            new ReviewToRead(request.Id, options.UserId), cancellationToken);

        if (review is null)
        {
            return ReviewErrors.NotFound;
        }

        var inBacklog = await backlog.AnyAsync(
            new BacklogEntryOfRead(review.ProjectId, options.UserId), cancellationToken);

        return ReviewResponse.From(review, inBacklog);
    }
}
