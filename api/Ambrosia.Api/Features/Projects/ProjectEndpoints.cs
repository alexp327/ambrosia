using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Dispatch;

namespace Ambrosia.Api.Features.Projects;

/// <summary>
/// What the new-review chooser reads from. Projects are not authored here —
/// this spec cannot create one — so the surface is a read and nothing else.
/// Registered explicitly from <c>Program.cs</c>: the HTTP surface has to be
/// readable without running the app. ADR-0006.
/// </summary>
public static class ProjectEndpoints
{
    public static void MapProjectEndpoints(this WebApplication app)
    {
        app.MapGet("/api/projects", async (
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(new ListProjects(), cancellationToken);

                return result.ToHttp(projects => Results.Ok(projects));
            })
            .WithName("ListProjects")
            .Produces<IReadOnlyList<ProjectResponse>>();
    }
}
