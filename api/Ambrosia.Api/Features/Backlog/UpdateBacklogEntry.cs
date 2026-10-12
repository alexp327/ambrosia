using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Backlog;

/// <summary>
/// The Recommender is the only thing on an entry a reviewer authors, so it is
/// the only thing an edit carries. Cleared with an empty string, as a Review's is.
/// </summary>
public sealed record UpdateBacklogEntry(Guid ProjectId, string Recommender) : ICommand<BacklogEntryResponse>;

/// <summary>
/// The body as it arrives. The Project is in the route, so binding it here too
/// would give a request two places to disagree with itself.
/// </summary>
public sealed record UpdateBacklogEntryRequest(string Recommender)
{
    public UpdateBacklogEntry For(Guid projectId) => new(projectId, Recommender);
}

public sealed class UpdateBacklogEntryValidator : AbstractValidator<UpdateBacklogEntry>
{
    public UpdateBacklogEntryValidator() =>
        // Required, because an edit with nothing in it would change nothing;
        // bounded, because the column is.
        RuleFor(request => request.Recommender).NotNull().MaximumLength(200);
}

/// <summary>
/// Tracked, because this entry is about to be written, and with its Project,
/// because the response carries it.
/// </summary>
internal sealed class BacklogEntryToRevise : Specification<BacklogEntry>
{
    public BacklogEntryToRevise(Guid projectId, Guid userId)
    {
        Query.Where(e => e.ProjectId == projectId && e.UserId == userId);
        Query.Include(e => e.Project);
    }
}

/// <summary>
/// The reviewer's own Review of the Project, if any, so the response carries
/// the same summary a read of the entry does.
/// </summary>
internal sealed class ReviewOfRevisedEntry : Specification<Review>
{
    public ReviewOfRevisedEntry(Guid projectId, Guid userId)
    {
        Query.Where(r => r.ProjectId == projectId && r.UserId == userId);
        Query.AsNoTracking();
    }
}

public sealed class UpdateBacklogEntryHandler(
    IBacklogRepository backlog,
    IReviewRepository reviews,
    AmbrosiaOptions options) : IHandler<UpdateBacklogEntry, BacklogEntryResponse>
{
    public async Task<Result<BacklogEntryResponse>> HandleAsync(
        UpdateBacklogEntry request,
        CancellationToken cancellationToken)
    {
        var entry = await backlog.FirstOrDefaultAsync(
            new BacklogEntryToRevise(request.ProjectId, options.UserId), cancellationToken);

        if (entry is null)
        {
            return BacklogErrors.NotFound;
        }

        entry.ReviseRecommender(request.Recommender);
        await backlog.UpdateAsync(entry, cancellationToken);

        // Read after the write, not before: the command's one write is the
        // entry, and the summary is only what the response shows beside it.
        var review = await reviews.FirstOrDefaultAsync(
            new ReviewOfRevisedEntry(request.ProjectId, options.UserId), cancellationToken);

        return BacklogEntryResponse.From(entry, review);
    }
}
