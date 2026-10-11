using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;

namespace Ambrosia.Api.Features.Backlog;

/// <summary>
/// Every entry in the configured user's Backlog. Unpaged: one person's Backlog
/// is a screenful or two, not a dataset.
/// </summary>
public sealed record ListBacklog : IQuery<IReadOnlyList<BacklogEntryResponse>>;

/// <summary>
/// The longest-waiting first, so what has sat there longest is what a reviewer
/// sees first. The identifier breaks a tie, so the order is the same every time.
/// </summary>
internal sealed class BacklogToList : Specification<BacklogEntry>
{
    public BacklogToList(Guid userId)
    {
        Query.Where(e => e.UserId == userId);
        // Every row shows its Project's facts.
        Query.Include(e => e.Project);
        Query.OrderBy(e => e.DateAdded).ThenBy(e => e.Id);
        Query.AsNoTracking();
    }
}

public sealed class ListBacklogHandler(IBacklogRepository backlog, AmbrosiaOptions options)
    : IHandler<ListBacklog, IReadOnlyList<BacklogEntryResponse>>
{
    public async Task<Result<IReadOnlyList<BacklogEntryResponse>>> HandleAsync(
        ListBacklog request,
        CancellationToken cancellationToken)
    {
        var entries = await backlog.ListAsync(new BacklogToList(options.UserId), cancellationToken);

        return entries.Select(BacklogEntryResponse.From).ToArray();
    }
}
