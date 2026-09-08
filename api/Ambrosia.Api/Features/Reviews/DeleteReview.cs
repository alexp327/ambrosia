using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// Removes one Review and nothing else: a Project exists independently of
/// whether anyone has reviewed it.
/// </summary>
public sealed record DeleteReview(Guid Id) : ICommand<Nothing>;

/// <summary>
/// Tracked, and without the Project: a Review being deleted has nothing to
/// render, and loading the Project would only be work to throw away.
/// </summary>
internal sealed class ReviewToDelete : Specification<Review>
{
    public ReviewToDelete(Guid id, Guid userId) =>
        Query.Where(r => r.Id == id && r.UserId == userId);
}

public sealed class DeleteReviewHandler(IReviewRepository reviews, AmbrosiaOptions options)
    : IHandler<DeleteReview, Nothing>
{
    public async Task<Result<Nothing>> HandleAsync(
        DeleteReview request,
        CancellationToken cancellationToken)
    {
        var review = await reviews.FirstOrDefaultAsync(
            new ReviewToDelete(request.Id, options.UserId), cancellationToken);

        if (review is null)
        {
            return ReviewErrors.NotFound;
        }

        await reviews.DeleteAsync(review, cancellationToken);

        return Nothing.Value;
    }
}
