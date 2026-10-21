using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Features.Projects;
using Ambrosia.Api.Models;
using Ambrosia.Api.Validation;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// A new Review of a candidate the reviewer picked out of a search. The Project
/// arrives with it and is stored on this application's own row at the moment of
/// saving — that denormalisation is what makes every later read survive a
/// catalogue outage. ADR-0002.
///
/// No user identifier: identity is the current User's, read in the handler.
///
/// Date Recommended is optional, as YYYY-MM-DD, and none when left out or
/// empty. A first Review of a backlogged Project arrives with the entry's
/// because the form carried it, not because this reads the Backlog.
///
/// Remove From Backlog is the reviewer's answer, given before saving, to
/// whether a backlogged Project should leave the Backlog. Left out, it stays:
/// an entry is never removed silently. Asked of a Project that is not in the
/// Backlog, or no longer is, there is nothing to take out and that is not a
/// failure.
/// </summary>
public sealed record CreateReview(
    PickedCandidate Project,
    int Rating,
    string? Notes,
    string? Highlights,
    string? Recommender,
    DateOnly DateReviewed,
    bool OwnedPhysically,
    string? DateRecommended = null,
    bool RemoveFromBacklog = false) : ICommand<ReviewResponse>;

/// <summary>
/// Shape only. Whether the rating is in range is the entity's rule, and whether
/// the Project is already stored needs the database, so neither is here.
/// ADR-0008.
/// </summary>
public sealed class CreateReviewValidator : AbstractValidator<CreateReview>
{
    public CreateReviewValidator(TimeProvider time)
    {
        RuleFor(request => request.DateRecommended).MustBeADateRecommended(time);

        // The column this lands in is bounded, so an absurd value is rejected
        // with a message rather than by the database with a 500. Whether the
        // Project exists is not here: that needs the database, and the handler
        // is the only place that can answer it. ADR-0008.
        RuleFor(request => request.Recommender).MaximumLength(200);

        RuleFor(request => request.Project).NotNull().SetValidator(new PickedCandidateValidator());
    }
}

/// <summary>
/// A Project is identified by its MusicBrainz identifier, not by ours: the
/// candidate the reviewer picked knows only that. ADR-0001.
/// </summary>
internal sealed class ProjectByMusicBrainzId : Specification<Project>
{
    public ProjectByMusicBrainzId(Guid musicBrainzId)
    {
        Query.Where(p => p.MusicBrainzId == musicBrainzId);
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

/// <summary>
/// The reviewer's Backlog Entry for the Project, if there is one. Reviewing it
/// does not take it out: only the reviewer does that. ADR-0012. Tracked,
/// because the reviewer may have asked for it to be deleted.
/// </summary>
internal sealed class BacklogEntryOfProjectToReview : Specification<BacklogEntry>
{
    public BacklogEntryOfProjectToReview(Guid projectId, Guid userId) =>
        Query.Where(e => e.UserId == userId && e.ProjectId == projectId);
}

public sealed class CreateReviewHandler(
    IReviewRepository reviews,
    IProjectRepository projects,
    IBacklogRepository backlog,
    ICoverArtSource coverArt,
    ICurrentUser user) : IHandler<CreateReview, ReviewResponse>
{
    public async Task<Result<ReviewResponse>> HandleAsync(
        CreateReview request,
        CancellationToken cancellationToken)
    {
        var candidate = request.Project.ToCandidate();

        // The same candidate reviewed by two people, or reviewed and then
        // deleted, is one Project row: identity is the MusicBrainz identifier,
        // so a second reviewer reuses what the first one saved.
        var stored = await projects.FirstOrDefaultAsync(
            new ProjectByMusicBrainzId(candidate.MusicBrainzId), cancellationToken);

        if (stored is not null)
        {
            var existing = await reviews.FirstOrDefaultAsync(
                new ReviewOfProjectForUser(stored.Id, user.Id), cancellationToken);

            // One Review per Project per user: revisiting revises the existing
            // one, so a second is a conflict that names where to go instead.
            // This is why an Error carries a payload at all. ADR-0008.
            if (existing is not null)
            {
                return Error.Conflict(
                    "review.already_reviewed",
                    $"You have already reviewed {stored.Title}.",
                    new Dictionary<string, object?> { ["existingReviewId"] = existing.Id });
            }
        }

        // A Project nobody has saved rides along on the Review's navigation, so
        // the two are inserted together by the one write below. ADR-0007.
        var project = stored ?? Project.From(
            candidate, await CoverArtUrlAsync(candidate.MusicBrainzId, cancellationToken));

        var review = Review.Create(
            Guid.NewGuid(),
            // Never from the client: the identity is the current User's.
            user.Id,
            project,
            request.Rating,
            request.Notes,
            request.Highlights,
            request.Recommender,
            request.DateReviewed,
            request.OwnedPhysically,
            DateRecommendedRule.Parse(request.DateRecommended),
            // A Project already stored is attached by identifier alone: the row
            // was read untracked, and handing EF the instance would ask it to
            // insert the Project a second time.
            projectIsNew: stored is null);

        if (!review.IsSuccess)
        {
            return review.Error;
        }

        // Inserting the Project with it where the Project is new. ADR-0007.
        await reviews.AddAsync(review.Value, cancellationToken);

        // A Project nobody had stored cannot be in anyone's Backlog.
        var entry = stored is null ? null : await backlog.FirstOrDefaultAsync(
            new BacklogEntryOfProjectToReview(stored.Id, user.Id), cancellationToken);

        if (entry is not null && request.RemoveFromBacklog)
        {
            // A second write, committed or rolled back with the first: the
            // command runs in one transaction. ADR-0007.
            await backlog.DeleteAsync(entry, cancellationToken);
        }

        var inBacklog = entry is not null && !request.RemoveFromBacklog;

        return ReviewResponse.From(review.Value, project, inBacklog);
    }

    /// <summary>
    /// Artwork is decoration, so its service failing costs a grey tile and not
    /// the Review somebody just wrote. This is the whole reason it sits behind
    /// its own interface. ADR-0009.
    /// </summary>
    private async Task<string?> CoverArtUrlAsync(Guid musicBrainzId, CancellationToken cancellationToken)
    {
        var found = await coverArt.FrontCoverUrlAsync(musicBrainzId, cancellationToken);

        return found.IsSuccess ? found.Value : null;
    }
}
