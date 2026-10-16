using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Projects;

/// <summary>
/// What the Search screen offers: free text in, candidates out. This is the
/// only use case in the application that reads the catalogue, which is what lets
/// every other screen keep working while the catalogue is down. ADR-0002.
/// </summary>
public sealed record SearchProjects(string Query) : IQuery<IReadOnlyList<ProjectCandidateResponse>>;

/// <summary>
/// A candidate as the chooser reads it, plus the two things the catalogue cannot
/// know: whether this reviewer has already written about it, and whether it is
/// in their Backlog. Declared here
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
    Guid? ExistingReviewId,
    // The reviewer's own Backlog Entry for it, so Search can mark it and a
    // first Review can start from what was noted when it was backlogged,
    // without the browser reading the whole Backlog to find out.
    CandidateBacklogEntry? BacklogEntry)
{
    public static ProjectCandidateResponse From(
        ProjectCandidate candidate,
        string? coverArtUrl,
        Guid? existingReviewId,
        BacklogEntry? backlogEntry) => new(
        candidate.MusicBrainzId,
        candidate.Artist,
        candidate.Title,
        candidate.DisplayType,
        candidate.PrimaryType,
        candidate.SecondaryTypes,
        candidate.FirstReleaseDate,
        candidate.Genres,
        coverArtUrl,
        existingReviewId,
        backlogEntry is null
            ? null
            : new CandidateBacklogEntry(backlogEntry.Recommender, backlogEntry.DateRecommended));
}

/// <summary>
/// What a first Review carries over from the Backlog, and nothing else of the
/// entry: the chooser marks it and the form pre-fills from it.
/// </summary>
public sealed record CandidateBacklogEntry(string Recommender, DateOnly? DateRecommended);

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

internal sealed class BacklogEntriesOfProjectsForUser : Specification<BacklogEntry>
{
    public BacklogEntriesOfProjectsForUser(IReadOnlyList<Guid> projectIds, Guid userId)
    {
        Query.Where(e => e.UserId == userId && projectIds.Contains(e.ProjectId));
        Query.AsNoTracking();
    }
}

public sealed class SearchProjectsHandler(
    IProjectCatalog catalog,
    ICoverArtSource coverArt,
    IProjectRepository projects,
    IReviewRepository reviews,
    IBacklogRepository backlog,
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

        var holdings = await WhatThisReviewerHasAsync(candidates, cancellationToken);

        return candidates
            .Select(candidate => ProjectCandidateResponse.From(
                candidate,
                coverArt.GuessFrontCoverUrl(candidate.MusicBrainzId),
                holdings.ReviewOf(candidate.MusicBrainzId),
                holdings.BacklogEntryOf(candidate.MusicBrainzId)))
            .ToArray();
    }

    /// <summary>
    /// This reviewer's Reviews and Backlog Entries among the candidates, keyed
    /// by MusicBrainz identifier, since a candidate has no Project id yet.
    /// </summary>
    private sealed record ReviewerHoldings(
        IReadOnlyDictionary<Guid, Guid> ReviewIds,
        IReadOnlyDictionary<Guid, BacklogEntry> BacklogEntries)
    {
        public static ReviewerHoldings None { get; } = new(new Dictionary<Guid, Guid>(), new Dictionary<Guid, BacklogEntry>());

        public Guid? ReviewOf(Guid musicBrainzId) =>
            ReviewIds.TryGetValue(musicBrainzId, out var reviewId) ? reviewId : null;

        public BacklogEntry? BacklogEntryOf(Guid musicBrainzId) =>
            BacklogEntries.TryGetValue(musicBrainzId, out var entry) ? entry : null;
    }

    /// <summary>
    /// Which of these candidates this reviewer has already written about, and
    /// which are in their Backlog, by MusicBrainz identifier. A fixed three
    /// reads rather than some per candidate: a search returns twenty-five, and
    /// a screen that made twenty-five queries would be the slow list this app
    /// exists to replace.
    /// </summary>
    private async Task<ReviewerHoldings> WhatThisReviewerHasAsync(
            IReadOnlyList<ProjectCandidate> candidates,
            CancellationToken cancellationToken)
    {
        var musicBrainzIds = candidates.Select(candidate => candidate.MusicBrainzId).ToArray();

        var stored = await projects.ListAsync(
            new ProjectsWithMusicBrainzIds(musicBrainzIds), cancellationToken);

        if (stored.Count == 0)
        {
            return ReviewerHoldings.None;
        }

        Guid[] projectIds = [.. stored.Select(project => project.Id)];

        var myReviews = await reviews.ListAsync(
            new ReviewsOfProjectsForUser(projectIds, options.UserId), cancellationToken);
        var myBacklog = await backlog.ListAsync(
            new BacklogEntriesOfProjectsForUser(projectIds, options.UserId), cancellationToken);

        var musicBrainzIdOf = stored.ToDictionary(project => project.Id, project => project.MusicBrainzId);

        return new ReviewerHoldings(
            myReviews.ToDictionary(review => musicBrainzIdOf[review.ProjectId], review => review.Id),
            myBacklog.ToDictionary(entry => musicBrainzIdOf[entry.ProjectId]));
    }
}
