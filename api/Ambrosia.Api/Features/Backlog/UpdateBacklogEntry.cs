using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ambrosia.Api.Validation;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Backlog;

/// <summary>
/// What a reviewer authors on an entry: its Recommender, whether it is a
/// priority and its Date Recommended. Each is changed only when given, so the
/// page can edit one without restating the others. A Recommender and a Date
/// Recommended are cleared with an empty string, as a Review's text is.
/// </summary>
public sealed record UpdateBacklogEntry(Guid ProjectId, string? Recommender, bool? Priority, string? DateRecommended)
    : ICommand<BacklogEntryResponse>;

/// <summary>
/// The body as it arrives. The Project is in the route, so binding it here too
/// would give a request two places to disagree with itself.
/// </summary>
public sealed record UpdateBacklogEntryRequest(
    string? Recommender = null,
    bool? Priority = null,
    string? DateRecommended = null)
{
    public UpdateBacklogEntry For(Guid projectId) => new(projectId, Recommender, Priority, DateRecommended);
}

public sealed class UpdateBacklogEntryValidator : AbstractValidator<UpdateBacklogEntry>
{
    public UpdateBacklogEntryValidator(TimeProvider time)
    {
        // An edit with nothing in it would change nothing, so it is a mistake.
        RuleFor(request => request)
            .Must(request => request.Recommender is not null
                || request.Priority is not null
                || request.DateRecommended is not null)
            .WithName("body")
            .WithMessage("Give a recommender, a priority, a date recommended or some of them.");

        RuleFor(request => request.DateRecommended).MustBeADateRecommended(time);

        // Bounded, because the column is.
        RuleFor(request => request.Recommender).MaximumLength(200);
    }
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

        if (request.Recommender is { } recommender)
        {
            entry.ReviseRecommender(recommender);
        }

        if (request.Priority is { } priority)
        {
            entry.RevisePriority(priority);
        }

        if (request.DateRecommended is { } dateRecommended)
        {
            // Empty parses to none, which is how it is cleared.
            entry.ReviseDateRecommended(DateRecommendedRule.Parse(dateRecommended));
        }

        await backlog.UpdateAsync(entry, cancellationToken);

        // Read after the write, not before: the command's one write is the
        // entry, and the summary is only what the response shows beside it.
        var review = await reviews.FirstOrDefaultAsync(
            new ReviewOfRevisedEntry(request.ProjectId, options.UserId), cancellationToken);

        return BacklogEntryResponse.From(entry, review);
    }
}
