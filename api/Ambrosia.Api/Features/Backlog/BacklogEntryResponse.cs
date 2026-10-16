using Ambrosia.Api.Features.Projects;
using Ambrosia.Api.Models;

namespace Ambrosia.Api.Features.Backlog;

/// <summary>
/// How a Backlog Entry is sent, by every Backlog use case: the Project's facts
/// travel with it, because the Backlog page shows them on every row and must
/// not make one request per row. So does the reviewer's own Review of it, if
/// there is one, for the same reason.
/// </summary>
public sealed record BacklogEntryResponse(
    Guid Id,
    ProjectResponse Project,
    DateTimeOffset DateAdded,
    string Recommender,
    bool Priority,
    DateOnly? DateRecommended,
    BacklogReviewSummary? Review)
{
    /// <summary>
    /// The Project is passed in rather than read off the navigation, which is
    /// only populated where the Project was new or a read included it. The
    /// Review is passed in because an entry has no navigation to one at all:
    /// the two are related only by sharing a user and a Project.
    /// </summary>
    public static BacklogEntryResponse From(BacklogEntry entry, Project project, Review? review) => new(
        entry.Id,
        ProjectResponse.From(project),
        entry.DateAdded,
        entry.Recommender,
        entry.Priority,
        entry.DateRecommended,
        review is null ? null : new BacklogReviewSummary(review.Id, review.Rating, review.DateReviewed));

    public static BacklogEntryResponse From(BacklogEntry entry, Review? review) =>
        From(entry, entry.Project, review);
}

/// <summary>
/// What a reviewer thought last time, enough to decide whether to listen again
/// and to find the Review itself. Not the whole Review: the entry is not where
/// it is read.
/// </summary>
public sealed record BacklogReviewSummary(Guid Id, int Rating, DateOnly DateReviewed);
