using Ambrosia.Api.Data;
using Ambrosia.Api.Reviews;
using Microsoft.EntityFrameworkCore;

namespace Ambrosia.Api.Projects;

/// <summary>
/// What the new-review chooser reads from. Projects are not authored here —
/// this spec cannot create one — so the surface is a read and nothing else.
/// The next spec replaces the chooser's source with MusicBrainz search, at
/// which point this endpoint is what a reviewer's own catalogue is read from.
/// </summary>
public static class ProjectEndpoints
{
    public static void MapProjectEndpoints(this WebApplication app)
    {
        app.MapGet("/api/projects", async (AmbrosiaDbContext db, CancellationToken cancellationToken) =>
        {
            var projects = await db.Projects
                .AsNoTracking()
                .OrderBy(p => p.ArtistCredit)
                .ThenBy(p => p.Title)
                .ToListAsync(cancellationToken);

            return projects.Select(ProjectResponse.From);
        });
    }
}
