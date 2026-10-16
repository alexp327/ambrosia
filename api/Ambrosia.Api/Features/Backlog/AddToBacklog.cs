using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Features.Projects;
using Ambrosia.Api.Models;
using Ambrosia.Api.Validation;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Backlog;

/// <summary>
/// A candidate the reviewer picked out of a search, put in their Backlog. The
/// Project arrives with it, as it does with a new Review, and is stored as a row
/// of this application's own if it is not one already. ADR-0002, ADR-0012.
///
/// No date: when it was added is the server's to say. No user identifier:
/// identity is configuration, read in the handler.
///
/// Priority is optional and not priority when left out: a Project is added
/// as a fresh decision. Date Recommended is optional too, as YYYY-MM-DD, and
/// none when left out or empty: the server never guesses one.
/// </summary>
public sealed record AddToBacklog(
    PickedCandidate Project,
    string? Recommender,
    bool Priority = false,
    string? DateRecommended = null) : ICommand<BacklogEntryResponse>;

/// <summary>
/// Shape only. Whether the Project is already in the Backlog needs the
/// database, so it is the handler's to answer. ADR-0008.
/// </summary>
public sealed class AddToBacklogValidator : AbstractValidator<AddToBacklog>
{
    public AddToBacklogValidator(TimeProvider time)
    {
        RuleFor(request => request.DateRecommended).MustBeADateRecommended(time);

        // The column is bounded, so an absurd value is a message rather than a 500.
        RuleFor(request => request.Recommender).MaximumLength(200);

        RuleFor(request => request.Project).NotNull().SetValidator(new PickedCandidateValidator());
    }
}

/// <summary>
/// A Project is identified by its MusicBrainz identifier, not by ours: the
/// candidate the reviewer picked knows only that. ADR-0001.
/// </summary>
internal sealed class ProjectToBacklog : Specification<Project>
{
    public ProjectToBacklog(Guid musicBrainzId)
    {
        Query.Where(p => p.MusicBrainzId == musicBrainzId);
        // Read only to be copied into the response; attaching it to the new
        // entry would ask EF to insert the Project again.
        Query.AsNoTracking();
    }
}

internal sealed class BacklogEntryOfProjectForUser : Specification<BacklogEntry>
{
    public BacklogEntryOfProjectForUser(Guid projectId, Guid userId)
    {
        Query.Where(e => e.UserId == userId && e.ProjectId == projectId);
        Query.AsNoTracking();
    }
}

/// <summary>
/// A Project already stored may already be reviewed, and the response says so.
/// </summary>
internal sealed class ReviewOfProjectToBacklog : Specification<Review>
{
    public ReviewOfProjectToBacklog(Guid projectId, Guid userId)
    {
        Query.Where(r => r.UserId == userId && r.ProjectId == projectId);
        Query.AsNoTracking();
    }
}

public sealed class AddToBacklogHandler(
    IBacklogRepository backlog,
    IReviewRepository reviews,
    IProjectRepository projects,
    ICoverArtSource coverArt,
    TimeProvider time,
    AmbrosiaOptions options) : IHandler<AddToBacklog, BacklogEntryResponse>
{
    public async Task<Result<BacklogEntryResponse>> HandleAsync(
        AddToBacklog request,
        CancellationToken cancellationToken)
    {
        var candidate = request.Project.ToCandidate();

        // Reviewed, backlogged by someone else, or backlogged and removed: any
        // of these left a row, and identity is the MusicBrainz identifier, so
        // that row is the Project. ADR-0012.
        var stored = await projects.FirstOrDefaultAsync(
            new ProjectToBacklog(candidate.MusicBrainzId), cancellationToken);

        // A Project is in a user's Backlog or not; adding it twice would say
        // nothing new, and the first entry's date and Recommender are the ones
        // that are true.
        if (stored is not null && await backlog.AnyAsync(
                new BacklogEntryOfProjectForUser(stored.Id, options.UserId), cancellationToken))
        {
            return Error.Conflict(
                "backlog.already_backlogged",
                $"{stored.Title} is already in your Backlog.");
        }

        var project = stored ?? Project.From(
            candidate, await CoverArtUrlAsync(candidate.MusicBrainzId, cancellationToken));

        var entry = BacklogEntry.Create(
            Guid.NewGuid(),
            // Never from the client: the identity is configuration.
            options.UserId,
            project,
            time.GetUtcNow(),
            request.Recommender,
            request.Priority,
            DateRecommendedRule.Parse(request.DateRecommended),
            projectIsNew: stored is null);

        // The single write this command performs, inserting the Project with it
        // where the Project is new. ADR-0007.
        await backlog.AddAsync(entry, cancellationToken);

        // A new Project cannot have been reviewed; a stored one may have been.
        var review = stored is null
            ? null
            : await reviews.FirstOrDefaultAsync(
                new ReviewOfProjectToBacklog(stored.Id, options.UserId), cancellationToken);

        return BacklogEntryResponse.From(entry, project, review);
    }

    /// <summary>
    /// Artwork is decoration, so its service failing costs a grey tile and not
    /// the entry. ADR-0009.
    /// </summary>
    private async Task<string?> CoverArtUrlAsync(Guid musicBrainzId, CancellationToken cancellationToken)
    {
        var found = await coverArt.FrontCoverUrlAsync(musicBrainzId, cancellationToken);

        return found.IsSuccess ? found.Value : null;
    }
}
