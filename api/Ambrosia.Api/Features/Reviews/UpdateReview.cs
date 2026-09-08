using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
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
    bool? OwnsVinyl,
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
    bool? OwnsVinyl,
    bool? NeedsReduxReview)
{
    public UpdateReview For(Guid id) => new(
        id, Rating, Notes, Highlights, Recommender, DateReviewed, OwnsVinyl, NeedsReduxReview);
}

public sealed class UpdateReviewValidator : AbstractValidator<UpdateReview>
{
    public UpdateReviewValidator() =>
        RuleFor(request => request.Recommender).MaximumLength(200);
}

public sealed class UpdateReviewHandler(IReviewRepository reviews, AmbrosiaOptions options)
    : IHandler<UpdateReview, ReviewResponse>
{
    public async Task<Result<ReviewResponse>> HandleAsync(
        UpdateReview request,
        CancellationToken cancellationToken)
    {
        var review = await reviews.FirstOrDefaultAsync(
            new ReviewByIdForUser(request.Id, options.UserId, tracked: true), cancellationToken);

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
            request.OwnsVinyl,
            request.NeedsReduxReview);

        if (!revised.IsSuccess)
        {
            return revised.Error;
        }

        await reviews.UpdateAsync(review, cancellationToken);

        return ReviewResponse.From(review);
    }
}
