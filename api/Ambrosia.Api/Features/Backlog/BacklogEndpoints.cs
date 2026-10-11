using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Dispatch;

namespace Ambrosia.Api.Features.Backlog;

/// <summary>
/// The REST surface over the Backlog. Every route is one dispatch and one
/// mapping, as in every other endpoint file. ADR-0006.
///
/// Errors are uniform ProblemDetails and so are not declared per endpoint.
/// </summary>
public static class BacklogEndpoints
{
    public static void MapBacklogEndpoints(this WebApplication app)
    {
        app.MapGet("/api/backlog", async (
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(new ListBacklog(), cancellationToken);

                return result.ToHttp(entries => Results.Ok(entries));
            })
            .WithName("ListBacklog")
            .Produces<IReadOnlyList<BacklogEntryResponse>>();

        app.MapPost("/api/backlog", async (
                AddToBacklog request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(request, cancellationToken);

                // No Location: an entry has no address of its own yet, only
                // its place in the list.
                return result.ToHttp(entry => Results.Created((string?)null, entry));
            })
            .WithName("AddToBacklog")
            .Produces<BacklogEntryResponse>(StatusCodes.Status201Created);
    }
}
