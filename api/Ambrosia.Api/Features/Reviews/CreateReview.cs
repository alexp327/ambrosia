using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// A new Review against a Project that already exists. There is no way to
/// create a Project here: its MusicBrainz identifier is mandatory (ADR-0001)
/// and the catalogue that supplies one is the next spec.
///
/// No user identifier: identity is configuration, read in the handler.
/// </summary>
public sealed record CreateReview(
    Guid ProjectId,
    int Rating,
    string? Notes,
    string? Highlights,
    string? Recommender,
    DateOnly DateReviewed,
    bool OwnsVinyl,
    bool NeedsReduxReview) : ICommand<ReviewResponse>;

/// <summary>
/// Shape only. Whether the rating is in range is the entity's rule, and whether
/// the Project exists needs the database, so neither is here. ADR-0008.
/// </summary>
public sealed class CreateReviewValidator : AbstractValidator<CreateReview>
{
    public CreateReviewValidator()
    {
        // The column this lands in is bounded, so an absurd value is rejected
        // with a message rather than by the database with a 500. Whether the
        // Project exists is not here: that needs the database, and the handler
        // is the only place that can answer it. ADR-0008.
        RuleFor(request => request.Recommender).MaximumLength(200);
    }
}

internal sealed class ProjectById : Specification<Project>
{
    public ProjectById(Guid id)
    {
        Query.Where(p => p.Id == id);
        // Read only to be looked at and copied into the response; attaching it
        // to the new Review would ask EF to insert the Project again.
        Query.AsNoTracking();
    }
}

internal sealed class ReviewOfProjectForUser : Specification<Review>
{
    public ReviewOfProjectForUser(Guid projectId, Guid userId)
    {
        Query.Where(r => r.UserId == userId && r.ProjectId == projectId);
        Query.AsNoTracking();
    }
}

public sealed class CreateReviewHandler(
    IReviewRepository reviews,
    IProjectRepository projects,
    AmbrosiaOptions options) : IHandler<CreateReview, ReviewResponse>
{
    public async Task<Result<ReviewResponse>> HandleAsync(
        CreateReview request,
        CancellationToken cancellationToken)
    {
        // Built first, so an out-of-range rating is rejected before anything is
        // looked up: a bad rating is a bad rating whether or not the Project
        // exists or has been reviewed already.
        var review = Review.Create(
            Guid.NewGuid(),
            // Never from the client: the identity is configuration.
            options.UserId,
            request.ProjectId,
            request.Rating,
            request.Notes,
            request.Highlights,
            request.Recommender,
            request.DateReviewed,
            request.OwnsVinyl,
            request.NeedsReduxReview);

        if (!review.IsSuccess)
        {
            return review.Error;
        }

        var project = await projects.FirstOrDefaultAsync(
            new ProjectById(request.ProjectId), cancellationToken);

        if (project is null)
        {
            return Error.Validation(
                "review.project_not_found", "No such project.", "projectId");
        }

        var existing = await reviews.FirstOrDefaultAsync(
            new ReviewOfProjectForUser(request.ProjectId, options.UserId), cancellationToken);

        // One Review per Project per user: revisiting revises the existing one,
        // so a second is a conflict that names where to go instead. This is why
        // an Error carries a payload at all. ADR-0008.
        if (existing is not null)
        {
            return Error.Conflict(
                "review.already_reviewed",
                $"You have already reviewed {project.Title}.",
                new Dictionary<string, object?> { ["existingReviewId"] = existing.Id });
        }

        // The single write this command performs. ADR-0007.
        await reviews.AddAsync(review.Value, cancellationToken);

        return ReviewResponse.From(review.Value, project);
    }
}
