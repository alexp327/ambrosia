using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Models;
using Ardalis.Specification;

namespace Ambrosia.Api.Features.Projects;

/// <summary>
/// Everything the new-review chooser can pick from. No filter and no paging:
/// the catalogue is small until the MusicBrainz spec replaces where these come
/// from, and the browser already holds the whole list to filter it.
/// </summary>
public sealed record ListProjects : IQuery<IReadOnlyList<ProjectResponse>>;

/// <summary>Alphabetical, because the chooser is read by eye.</summary>
internal sealed class ProjectsInCatalogueOrder : Specification<Project>
{
    public ProjectsInCatalogueOrder()
    {
        Query.OrderBy(p => p.Artist).ThenBy(p => p.Title);
        Query.AsNoTracking();
    }
}

public sealed class ListProjectsHandler(IProjectRepository projects)
    : IHandler<ListProjects, IReadOnlyList<ProjectResponse>>
{
    public async Task<Result<IReadOnlyList<ProjectResponse>>> HandleAsync(
        ListProjects request,
        CancellationToken cancellationToken)
    {
        var found = await projects.ListAsync(new ProjectsInCatalogueOrder(), cancellationToken);

        return found.Select(ProjectResponse.From).ToArray();
    }
}
