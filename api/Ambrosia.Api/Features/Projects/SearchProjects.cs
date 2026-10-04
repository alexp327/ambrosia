using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Projects;

/// <summary>
/// What the New Review screen offers: free text in, candidates out. This is the
/// only use case in the application that reads the catalogue, which is what lets
/// every other screen keep working while the catalogue is down. ADR-0002.
/// </summary>
public sealed record SearchProjects(string Query) : IQuery<IReadOnlyList<ProjectCandidateResponse>>;

/// <summary>
/// A candidate as the chooser reads it, plus the one thing the catalogue cannot
/// know: whether this reviewer has already written about it. Declared here
/// rather than beside <c>ProjectResponse</c> because exactly one use case
/// returns it, and a candidate is not a Project until someone saves one.
/// </summary>
public sealed record ProjectCandidateResponse(
    Guid MusicBrainzId,
    string Artist,
    string Title,
    string? Type,
    string? PrimaryType,
    IReadOnlyList<string> SecondaryTypes,
    string? FirstReleaseDate,
    IReadOnlyList<string> Genres,
    // A guess, not a lookup, so the browser must fall back where it leads
    // nowhere. ICoverArtSource.GuessFrontCoverUrl.
    string? CoverArtUrl,
    // The Review this reviewer already wrote, so the chooser can take them
    // there rather than letting them start a second one it would refuse.
    Guid? ExistingReviewId)
{
    public static ProjectCandidateResponse From(
        ProjectCandidate candidate,
        string? coverArtUrl,
        Guid? existingReviewId) => new(
        candidate.MusicBrainzId,
        candidate.Artist,
        candidate.Title,
        candidate.DisplayType,
        candidate.PrimaryType,
        candidate.SecondaryTypes,
        candidate.FirstReleaseDate,
        candidate.Genres,
        coverArtUrl,
        existingReviewId);
}

/// <summary>
/// Shape only: an empty search is a mistake worth naming rather than a request
/// worth spending against a rate-limited service.
/// </summary>
public sealed class SearchProjectsValidator : AbstractValidator<SearchProjects>
{
    public SearchProjectsValidator()
    {
        RuleFor(request => request.Query).NotEmpty().MaximumLength(200);
    }
}

/// <summary>
/// The Projects this application already stores for the candidates a search
/// returned. Matched on the MusicBrainz identifier, which is a Project's
/// identity (ADR-0001) and the only thing a candidate and a Project share.
/// </summary>
internal sealed class ProjectsWithMusicBrainzIds : Specification<Project>
{
    public ProjectsWithMusicBrainzIds(IReadOnlyList<Guid> musicBrainzIds)
    {
        Query.Where(p => musicBrainzIds.Contains(p.MusicBrainzId));
        Query.AsNoTracking();
    }
}

internal sealed class ReviewsOfProjectsForUser : Specification<Review>
{
    public ReviewsOfProjectsForUser(IReadOnlyList<Guid> projectIds, Guid userId)
    {
        Query.Where(r => r.UserId == userId && projectIds.Contains(r.ProjectId));
        Query.AsNoTracking();
    }
}

public sealed class SearchProjectsHandler(
    IProjectCatalog catalog,
    ICoverArtSource coverArt,
    IProjectRepository projects,
    IReviewRepository reviews,
    AmbrosiaOptions options) : IHandler<SearchProjects, IReadOnlyList<ProjectCandidateResponse>>
{
    public async Task<Result<IReadOnlyList<ProjectCandidateResponse>>> HandleAsync(
        SearchProjects request,
        CancellationToken cancellationToken)
    {
        var found = await catalog.SearchAsync(request.Query, cancellationToken);

        // Passed straight through rather than reworded: a search failing is the
        // catalogue's own documented failure, and the screen tells the reviewer
        // it is transient. ADR-0002.
        if (!found.IsSuccess)
        {
            return found.Error;
        }

        var candidates = found.Value;

        if (candidates.Count == 0)
        {
            return Array.Empty<ProjectCandidateResponse>();
        }

        var alreadyReviewed = await AlreadyReviewedAsync(candidates, cancellationToken);

        return candidates
            .Select(candidate => ProjectCandidateResponse.From(
                candidate,
                coverArt.GuessFrontCoverUrl(candidate.MusicBrainzId),
                alreadyReviewed.TryGetValue(candidate.MusicBrainzId, out var reviewId) ? reviewId : null))
            .ToArray();
    }

    /// <summary>
    /// Which of these candidates this reviewer has already written about, by
    /// MusicBrainz identifier. Two reads rather than one per candidate: a search
    /// returns twenty-five, and a screen that made twenty-five queries would be
    /// the slow list this app exists to replace.
    /// </summary>
    private async Task<Dictionary<Guid, Guid>> AlreadyReviewedAsync(
        IReadOnlyList<ProjectCandidate> candidates,
        CancellationToken cancellationToken)
    {
        var musicBrainzIds = candidates.Select(candidate => candidate.MusicBrainzId).ToArray();

        var stored = await projects.ListAsync(
            new ProjectsWithMusicBrainzIds(musicBrainzIds), cancellationToken);

        if (stored.Count == 0)
        {
            return [];
        }

        var mine = await reviews.ListAsync(
            new ReviewsOfProjectsForUser([.. stored.Select(project => project.Id)], options.UserId),
            cancellationToken);

        var reviewByProject = mine.ToDictionary(review => review.ProjectId, review => review.Id);

        return stored
            .Where(project => reviewByProject.ContainsKey(project.Id))
            .ToDictionary(project => project.MusicBrainzId, project => reviewByProject[project.Id]);
    }
}
