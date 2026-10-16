using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Backlog;

/// <summary>
/// Random and Roll again: one entry, chosen with equal odds from the whole
/// Backlog as the list's filters and search narrow it, on the server, so an
/// entry the browser hasn't loaded has the same chance as one it has.
///
/// The parameters arrive raw, as <see cref="ListBacklog"/>'s do, and mean what
/// <see cref="BacklogList.Vocabulary"/> says, less its sort: a pick has no
/// order. <c>except</c> names the Project already on screen, so Roll again
/// never lands where it is.
/// </summary>
public sealed record PickFromBacklog(IReadOnlyDictionary<string, string[]> Parameters)
    : IQuery<BacklogEntryResponse>
{
    public const string ExceptParameter = "except";

    internal IReadOnlyDictionary<string, string[]> Filters =>
        Parameters.Where(parameter => parameter.Key != ExceptParameter).ToDictionary();

    /// <summary>Only once the validator has passed it.</summary>
    internal Guid? Except =>
        Parameters.TryGetValue(ExceptParameter, out var values) ? Guid.Parse(values[0]) : null;
}

public sealed class PickFromBacklogValidator : AbstractValidator<PickFromBacklog>
{
    public PickFromBacklogValidator()
    {
        RuleFor(request => request.Parameters).Custom((parameters, context) =>
        {
            if (parameters.TryGetValue(PickFromBacklog.ExceptParameter, out var except)
                && (except.Length != 1 || !Guid.TryParse(except[0], out _)))
            {
                context.AddFailure(
                    PickFromBacklog.ExceptParameter,
                    except.Length != 1
                        ? $"'{PickFromBacklog.ExceptParameter}' can only be given once."
                        : $"'{except[0]}' is not a Project id to leave out.");
            }

            BacklogList.Vocabulary.ValidateFilters(
                parameters.Where(parameter => parameter.Key != PickFromBacklog.ExceptParameter).ToDictionary(),
                (name, message) => context.AddFailure(name, message));
        });
    }
}

/// <summary>
/// The candidates, in the order of their own ids so that one offset always
/// names one entry: counted whole, then read one at a random offset. Counting
/// ignores the offset.
/// </summary>
internal sealed class BacklogToPickFrom : Specification<BacklogEntry>
{
    public BacklogToPickFrom(
        Guid userId,
        Action<ISpecificationBuilder<BacklogEntry>> narrow,
        Guid? except,
        int offset = 0)
    {
        Query.Where(e => e.UserId == userId);

        if (except is { } projectId)
        {
            Query.Where(e => e.ProjectId != projectId);
        }

        narrow(Query);

        Query.OrderBy(e => e.Id).Skip(offset).Take(1);

        // The pick is sent as its page reads it.
        Query.Include(e => e.Project);
        Query.AsNoTracking();
    }
}

/// <summary>The reviewer's own Review of the picked Project, if any, as its page shows it.</summary>
internal sealed class ReviewOfPickToRead : Specification<Review>
{
    public ReviewOfPickToRead(Guid projectId, Guid userId)
    {
        Query.Where(r => r.ProjectId == projectId && r.UserId == userId);
        Query.AsNoTracking();
    }
}

public sealed class PickFromBacklogHandler(
    IBacklogRepository backlog,
    IReviewRepository reviews,
    AmbrosiaOptions options) : IHandler<PickFromBacklog, BacklogEntryResponse>
{
    private static readonly Error NothingToPick =
        Error.NotFound("backlog.nothing_to_pick", "Nothing in the Backlog fits that.");

    public async Task<Result<BacklogEntryResponse>> HandleAsync(
        PickFromBacklog request,
        CancellationToken cancellationToken)
    {
        var narrow = BacklogList.Vocabulary.Narrow(request.Filters);

        var candidates = await backlog.CountAsync(
            new BacklogToPickFrom(options.UserId, narrow, request.Except),
            cancellationToken);

        // An entry taken out between the count and the read leaves the offset
        // past the end, which reads as nothing, as an empty Backlog does.
        var picked = candidates == 0
            ? null
            : await backlog.FirstOrDefaultAsync(
                new BacklogToPickFrom(options.UserId, narrow, request.Except, Random.Shared.Next(candidates)),
                cancellationToken);

        if (picked is null)
        {
            return NothingToPick;
        }

        var review = await reviews.FirstOrDefaultAsync(
            new ReviewOfPickToRead(picked.ProjectId, options.UserId), cancellationToken);

        return BacklogEntryResponse.From(picked, review);
    }
}
