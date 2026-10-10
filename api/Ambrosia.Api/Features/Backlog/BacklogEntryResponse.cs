using Ambrosia.Api.Features.Projects;
using Ambrosia.Api.Models;

namespace Ambrosia.Api.Features.Backlog;

/// <summary>
/// How a Backlog Entry is sent, by every Backlog use case: the Project's facts
/// travel with it, because the Backlog page shows them on every row and must
/// not make one request per row.
/// </summary>
public sealed record BacklogEntryResponse(
    Guid Id,
    ProjectResponse Project,
    DateTimeOffset DateAdded,
    string Recommender)
{
    /// <summary>
    /// The Project is passed in rather than read off the navigation, which is
    /// only populated where the Project was new or a read included it.
    /// </summary>
    public static BacklogEntryResponse From(BacklogEntry entry, Project project) => new(
        entry.Id,
        ProjectResponse.From(project),
        entry.DateAdded,
        entry.Recommender);

    public static BacklogEntryResponse From(BacklogEntry entry) => From(entry, entry.Project);
}
