using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;

namespace Ambrosia.Api.Features.Backlog;

/// <summary>
/// Takes a Project out of the reviewer's Backlog and nothing else: the Project
/// stays, to be reused if it is added again, and any Review of it is a judgment
/// that leaving the Backlog does not touch. ADR-0012.
/// </summary>
public sealed record RemoveFromBacklog(Guid ProjectId) : ICommand<Nothing>;

/// <summary>Tracked, and without the Project: an entry being removed has nothing to render.</summary>
internal sealed class BacklogEntryToRemove : Specification<BacklogEntry>
{
    public BacklogEntryToRemove(Guid projectId, Guid userId) =>
        Query.Where(e => e.ProjectId == projectId && e.UserId == userId);
}

public sealed class RemoveFromBacklogHandler(IBacklogRepository backlog, AmbrosiaOptions options)
    : IHandler<RemoveFromBacklog, Nothing>
{
    public async Task<Result<Nothing>> HandleAsync(
        RemoveFromBacklog request,
        CancellationToken cancellationToken)
    {
        var entry = await backlog.FirstOrDefaultAsync(
            new BacklogEntryToRemove(request.ProjectId, options.UserId), cancellationToken);

        if (entry is null)
        {
            return BacklogErrors.NotFound;
        }

        await backlog.DeleteAsync(entry, cancellationToken);

        return Nothing.Value;
    }
}
