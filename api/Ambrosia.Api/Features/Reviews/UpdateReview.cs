using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Models;
using Ambrosia.Api.Validation;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// A partial update: a field left out is a field left alone. Free text is
/// cleared by sending an empty string rather than a null, which keeps "not
/// supplied" and "cleared" apart without a wrapper type on every property.
/// A Date Recommended is cleared the same way, so it arrives as text.
///
/// Nothing is carried from the Backlog: revising a Review keeps what it
/// recorded. Remove From Backlog is the reviewer's answer, given before saving,
/// to whether the Project should now leave it, as on a first Review.
/// </summary>
public sealed record UpdateReview(
    Guid Id,
    int? Rating,
    string? Notes,
    string? Highlights,
    string? Recommender,
    DateOnly? DateReviewed,
    bool? OwnedPhysically,
    string? DateRecommended = null,
    bool RemoveFromBacklog = false) : ICommand<ReviewResponse>;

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
    string? DateRecommended = null,
    bool RemoveFromBacklog = false)
{
    public UpdateReview For(Guid id) => new(
        id, Rating, Notes, Highlights, Recommender, DateReviewed, OwnedPhysically, DateRecommended,
        RemoveFromBacklog);
}

public sealed class UpdateReviewValidator : AbstractValidator<UpdateReview>
{
    public UpdateReviewValidator(TimeProvider time)
    {
        RuleFor(request => request.Recommender).MaximumLength(200);
        RuleFor(request => request.DateRecommended).MustBeADateRecommended(time);
    }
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

/// <summary>
/// The reviewer's Backlog Entry for the revised Review's Project, if there is
/// one. Revising never takes it out unless the reviewer asked. ADR-0012.
/// Tracked, because they may have.
/// </summary>
internal sealed class BacklogEntryOfRevised : Specification<BacklogEntry>
{
    public BacklogEntryOfRevised(Guid projectId, Guid userId) =>
        Query.Where(e => e.UserId == userId && e.ProjectId == projectId);
}

public sealed class UpdateReviewHandler(
    IReviewRepository reviews,
    IBacklogRepository backlog,
    ICurrentUser user) : IHandler<UpdateReview, ReviewResponse>
{
    public async Task<Result<ReviewResponse>> HandleAsync(
        UpdateReview request,
        CancellationToken cancellationToken)
    {
        var review = await reviews.FirstOrDefaultAsync(
            new ReviewToRevise(request.Id, user.Id), cancellationToken);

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
            request.OwnedPhysically);

        if (!revised.IsSuccess)
        {
            return revised.Error;
        }

        if (request.DateRecommended is { } dateRecommended)
        {
            // Empty parses to none, which is how it is cleared.
            review.ReviseDateRecommended(DateRecommendedRule.Parse(dateRecommended));
        }

        await reviews.UpdateAsync(review, cancellationToken);

        var entry = await backlog.FirstOrDefaultAsync(
            new BacklogEntryOfRevised(review.ProjectId, user.Id), cancellationToken);

        if (entry is not null && request.RemoveFromBacklog)
        {
            // A second write, committed or rolled back with the first: the
            // command runs in one transaction. ADR-0007.
            await backlog.DeleteAsync(entry, cancellationToken);
        }

        var inBacklog = entry is not null && !request.RemoveFromBacklog;

        return ReviewResponse.From(review, inBacklog);
    }
}
