using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// A new Review of a candidate the reviewer picked out of a search. The Project
/// arrives with it and is stored on this application's own row at the moment of
/// saving — that denormalisation is what makes every later read survive a
/// catalogue outage. ADR-0002.
///
/// No user identifier: identity is configuration, read in the handler.
/// </summary>
public sealed record CreateReview(
    ReviewedProject Project,
    int Rating,
    string? Notes,
    string? Highlights,
    string? Recommender,
    DateOnly DateReviewed,
    bool OwnedPhysically,
    bool NeedsReduxReview) : ICommand<ReviewResponse>;

/// <summary>
/// The picked candidate, exactly as the chooser had it. Sent by the client
/// rather than looked up again here, because ADR-0002 says the catalogue is read
/// at search time only: saving a Review must not be able to fail because
/// somebody else's service is down.
///
/// There is no way to reach this with metadata a person typed — a search is the
/// only thing that produces a candidate, and a MusicBrainz identifier is
/// mandatory (ADR-0001).
/// </summary>
public sealed record ReviewedProject(
    Guid MusicBrainzId,
    string Artist,
    string Title,
    string? PrimaryType,
    IReadOnlyList<string>? SecondaryTypes,
    string? FirstReleaseDate,
    IReadOnlyList<string>? Genres)
{
    public ProjectCandidate ToCandidate() => new()
    {
        MusicBrainzId = MusicBrainzId,
        Artist = Artist,
        Title = Title,
        PrimaryType = PrimaryType,
        SecondaryTypes = SecondaryTypes ?? [],
        FirstReleaseDate = FirstReleaseDate,
        Genres = Genres ?? [],
    };
}

/// <summary>
/// Shape only. Whether the rating is in range is the entity's rule, and whether
/// the Project is already stored needs the database, so neither is here.
/// ADR-0008.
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

        RuleFor(request => request.Project).NotNull();

        // A Project's identity, and the one thing about it that cannot be
        // missing: ADR-0001.
        RuleFor(request => request.Project.MusicBrainzId)
            .NotEmpty()
            .When(request => request.Project is not null);

        When(request => request.Project is not null, () =>
        {
            RuleFor(request => request.Project.Artist).NotEmpty().MaximumLength(500);
            RuleFor(request => request.Project.Title).NotEmpty().MaximumLength(500);
            RuleFor(request => request.Project.PrimaryType).MaximumLength(50);
            // The stored column holds a partial date as text — "1994",
            // "1994-09", "1994-09-13" — and nothing longer is a date.
            RuleFor(request => request.Project.FirstReleaseDate).MaximumLength(10);
        });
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

public sealed class CreateReviewHandler(
    IReviewRepository reviews,
    IProjectRepository projects,
    ICoverArtSource coverArt,
    AmbrosiaOptions options) : IHandler<CreateReview, ReviewResponse>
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
                new ReviewOfProjectForUser(stored.Id, options.UserId), cancellationToken);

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
        // the two are inserted together by the single write below. ADR-0007.
        var project = stored ?? Project.From(
            candidate, await CoverArtUrlAsync(candidate.MusicBrainzId, cancellationToken));

        var review = Review.Create(
            Guid.NewGuid(),
            // Never from the client: the identity is configuration.
            options.UserId,
            project,
            request.Rating,
            request.Notes,
            request.Highlights,
            request.Recommender,
            request.DateReviewed,
            request.OwnedPhysically,
            request.NeedsReduxReview,
            // A Project already stored is attached by identifier alone: the row
            // was read untracked, and handing EF the instance would ask it to
            // insert the Project a second time.
            projectIsNew: stored is null);

        if (!review.IsSuccess)
        {
            return review.Error;
        }

        // The single write this command performs, inserting the Project with it
        // where the Project is new. ADR-0007.
        await reviews.AddAsync(review.Value, cancellationToken);

        return ReviewResponse.From(review.Value, project);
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
