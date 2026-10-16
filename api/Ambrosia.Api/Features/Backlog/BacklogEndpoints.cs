using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Dispatch;
using Ambrosia.Api.Listing;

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
                HttpRequest http,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(
                    new ListBacklog(ListParameters.From(http.Query)),
                    cancellationToken);

                return result.ToHttp(page => Results.Ok(page));
            })
            .WithName("ListBacklog")
            .Produces<ListPage<BacklogEntryResponse>>()
            .WithListParameters(BacklogList.Vocabulary);

        app.MapGet("/api/backlog/picker-values", async (
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(new ListBacklogPickerValues(), cancellationToken);

                return result.ToHttp(values => Results.Ok(values));
            })
            .WithName("ListBacklogPickerValues")
            .Produces<BacklogPickerValuesResponse>();

        // Not found when nothing is left to pick: Random and Roll again say so.
        app.MapGet("/api/backlog/random", async (
                HttpRequest http,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(
                    new PickFromBacklog(ListParameters.From(http.Query)),
                    cancellationToken);

                return result.ToHttp(entry => Results.Ok(entry));
            })
            .WithName("PickFromBacklog")
            .Produces<BacklogEntryResponse>()
            // Declared, unlike other errors, because it is an answer rather
            // than a failure: the browser reads it as "nothing to pick".
            .Produces(StatusCodes.Status404NotFound)
            .WithListFilters(
                BacklogList.Vocabulary,
                (PickFromBacklog.ExceptParameter, "A Project id never to pick: the entry already on screen."));

        app.MapPost("/api/backlog", async (
                AddToBacklog request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(request, cancellationToken);

                return result.ToHttp(entry =>
                    Results.Created($"/api/backlog/{entry.Project.Id}", entry));
            })
            .WithName("AddToBacklog")
            .Produces<BacklogEntryResponse>(StatusCodes.Status201Created);

        // An entry is addressed by its Project, which is in a user's Backlog at
        // most once, so its page keeps one address. See GetBacklogEntry.
        app.MapGet("/api/backlog/{projectId:guid}", async (
                Guid projectId,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(new GetBacklogEntry(projectId), cancellationToken);

                return result.ToHttp(entry => Results.Ok(entry));
            })
            .WithName("GetBacklogEntry")
            .Produces<BacklogEntryResponse>();

        app.MapPatch("/api/backlog/{projectId:guid}", async (
                Guid projectId,
                UpdateBacklogEntryRequest body,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(body.For(projectId), cancellationToken);

                return result.ToHttp(entry => Results.Ok(entry));
            })
            .WithName("UpdateBacklogEntry")
            .Produces<BacklogEntryResponse>();

        app.MapDelete("/api/backlog/{projectId:guid}", async (
                Guid projectId,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(new RemoveFromBacklog(projectId), cancellationToken);

                return result.ToHttp(_ => Results.NoContent());
            })
            .WithName("RemoveFromBacklog")
            .Produces(StatusCodes.Status204NoContent);
    }
}
