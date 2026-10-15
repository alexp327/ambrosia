using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Features.Backlog;
using Ambrosia.Api.Models;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// A partial update: a field left out is a field left alone. Free text is
/// cleared by sending an empty string rather than a null, which keeps "not
/// supplied" and "cleared" apart without a wrapper type on every property.
/// A Date Recommended is cleared the same way, so it arrives as text.
///
/// Nothing here reads the Backlog: revising a Review keeps what it recorded.
/// </summary>
public sealed record UpdateReview(
    Guid Id,
    int? Rating,
    string? Notes,
    string? Highlights,
    string? Recommender,
    DateOnly? DateReviewed,
    bool? OwnedPhysically,
    string? DateRecommended = null) : ICommand<ReviewResponse>;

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
    string? DateRecommended = null)
{
    public UpdateReview For(Guid id) => new(
        id, Rating, Notes, Highlights, Recommender, DateReviewed, OwnedPhysically, DateRecommended);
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
/// Whether the revised Review's Project is in the reviewer's Backlog. Revising
/// a Review never takes it out. ADR-0012.
/// </summary>
internal sealed class BacklogEntryOfRevised : Specification<BacklogEntry>
{
    public BacklogEntryOfRevised(Guid projectId, Guid userId)
    {
        Query.Where(e => e.UserId == userId && e.ProjectId == projectId);
        Query.AsNoTracking();
    }
}

public sealed class UpdateReviewHandler(
    IReviewRepository reviews,
    IBacklogRepository backlog,
    AmbrosiaOptions options) : IHandler<UpdateReview, ReviewResponse>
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

        var inBacklog = await backlog.AnyAsync(
            new BacklogEntryOfRevised(review.ProjectId, options.UserId), cancellationToken);

        return ReviewResponse.From(review, inBacklog);
    }
}
