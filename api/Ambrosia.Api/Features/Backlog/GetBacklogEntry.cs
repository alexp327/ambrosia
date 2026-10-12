using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;

namespace Ambrosia.Api.Features.Backlog;

/// <summary>
/// One entry, by its Project rather than its own id: a Project is in a user's
/// Backlog at most once, so the Project names the entry, and its page keeps one
/// address however often it leaves the Backlog and comes back.
/// </summary>
public sealed record GetBacklogEntry(Guid ProjectId) : IQuery<BacklogEntryResponse>;

/// <summary>
/// Scoped by user as well as Project: someone else's entry is not found rather
/// than forbidden, as someone else's Review is.
/// </summary>
internal sealed class BacklogEntryToRead : Specification<BacklogEntry>
{
    public BacklogEntryToRead(Guid projectId, Guid userId)
    {
        Query.Where(e => e.ProjectId == projectId && e.UserId == userId);
        // The page shows the Project's facts.
        Query.Include(e => e.Project);
        Query.AsNoTracking();
    }
}

/// <summary>
/// The reviewer's own Review of the Project, if any, for the summary the page
/// shows. Its own read: an entry has no navigation to a Review.
/// </summary>
internal sealed class ReviewOfEntryToRead : Specification<Review>
{
    public ReviewOfEntryToRead(Guid projectId, Guid userId)
    {
        Query.Where(r => r.ProjectId == projectId && r.UserId == userId);
        Query.AsNoTracking();
    }
}

public sealed class GetBacklogEntryHandler(
    IBacklogRepository backlog,
    IReviewRepository reviews,
    AmbrosiaOptions options) : IHandler<GetBacklogEntry, BacklogEntryResponse>
{
    public async Task<Result<BacklogEntryResponse>> HandleAsync(
        GetBacklogEntry request,
        CancellationToken cancellationToken)
    {
        var entry = await backlog.FirstOrDefaultAsync(
            new BacklogEntryToRead(request.ProjectId, options.UserId), cancellationToken);

        if (entry is null)
        {
            return BacklogErrors.NotFound;
        }

        var review = await reviews.FirstOrDefaultAsync(
            new ReviewOfEntryToRead(request.ProjectId, options.UserId), cancellationToken);

        return BacklogEntryResponse.From(entry, review);
    }
}
