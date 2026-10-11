using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Dispatch;

namespace Ambrosia.Api.Features.Projects;

/// <summary>
/// What the Search screen searches. Projects are still not authored here: a
/// Project comes into existence only when a reviewer saves a Review of a
/// candidate or adds one to their Backlog, so the surface is a search and
/// nothing else. Registered
/// explicitly from <c>Program.cs</c>: the HTTP surface has to be readable
/// without running the app. ADR-0006.
/// </summary>
public static class ProjectEndpoints
{
    public static void MapProjectEndpoints(this WebApplication app)
    {
        app.MapGet("/api/projects/search", async (
                string query,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(new SearchProjects(query), cancellationToken);

                return result.ToHttp(candidates => Results.Ok(candidates));
            })
            .WithName("SearchProjects")
            .Produces<IReadOnlyList<ProjectCandidateResponse>>();
    }
}
