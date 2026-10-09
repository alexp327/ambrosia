using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// A partial update: a field left out is a field left alone. Free text is
/// cleared by sending an empty string rather than a null, which keeps "not
/// supplied" and "cleared" apart without a wrapper type on every property.
/// </summary>
public sealed record UpdateReview(
    Guid Id,
    int? Rating,
    string? Notes,
    string? Highlights,
    string? Recommender,
    DateOnly? DateReviewed,
    bool? OwnedPhysically,
    bool? NeedsReduxReview) : ICommand<ReviewResponse>;

/// <summary>
/// The body as it arrives. The Review's id is in the route, so binding it here
/// too would give a request two places to disagree with itself.
/// </summary>
public sealed record UpdateReviewRequest(
    int? Rating,
    string? Notes,
    string? Highlights,
    string? Recommender,
    DateOnly? DateReviewed,
    bool? OwnedPhysically,
    bool? NeedsReduxReview)
{
    public UpdateReview For(Guid id) => new(
        id, Rating, Notes, Highlights, Recommender, DateReviewed, OwnedPhysically, NeedsReduxReview);
}

public sealed class UpdateReviewValidator : AbstractValidator<UpdateReview>
{
    public UpdateReviewValidator() =>
        RuleFor(request => request.Recommender).MaximumLength(200);
}

/// <summary>
/// Tracked, because this Review is about to be written, and with its Project,
/// because the response carries it. Scoped by user as well as id: someone
/// else's Review is not found rather than forbidden.
/// </summary>
internal sealed class ReviewToRevise : Specification<Review>
{
    public ReviewToRevise(Guid id, Guid userId)
    {
        Query.Where(r => r.Id == id && r.UserId == userId);
        Query.Include(r => r.Project);
    }
}

public sealed class UpdateReviewHandler(IReviewRepository reviews, AmbrosiaOptions options)
    : IHandler<UpdateReview, ReviewResponse>
{
    public async Task<Result<ReviewResponse>> HandleAsync(
        UpdateReview request,
        CancellationToken cancellationToken)
    {
        var review = await reviews.FirstOrDefaultAsync(
            new ReviewToRevise(request.Id, options.UserId), cancellationToken);

        if (review is null)
        {
            return ReviewErrors.NotFound;
        }

        // The entity accepts or rejects the whole revision before changing
        // anything, so a rejected rating cannot leave part of an edit behind.
        var revised = review.Revise(
            request.Rating,
            request.Notes,
            request.Highlights,
            request.Recommender,
            request.DateReviewed,
            request.OwnedPhysically,
            request.NeedsReduxReview);

        if (!revised.IsSuccess)
        {
            return revised.Error;
        }

        await reviews.UpdateAsync(review, cancellationToken);

        return ReviewResponse.From(review);
    }
}
