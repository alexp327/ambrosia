using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// Removes one Review and nothing else: a Project exists independently of
/// whether anyone has reviewed it.
/// </summary>
public sealed record DeleteReview(Guid Id) : ICommand<Nothing>;

public sealed class DeleteReviewHandler(IReviewRepository reviews, AmbrosiaOptions options)
    : IHandler<DeleteReview, Nothing>
{
    public async Task<Result<Nothing>> HandleAsync(
        DeleteReview request,
        CancellationToken cancellationToken)
    {
        var review = await reviews.FirstOrDefaultAsync(
            new ReviewByIdForUser(request.Id, options.UserId, withProject: false, tracked: true),
            cancellationToken);

        if (review is null)
        {
            return ReviewErrors.NotFound;
        }

        await reviews.DeleteAsync(review, cancellationToken);

        return Nothing.Value;
    }
}
