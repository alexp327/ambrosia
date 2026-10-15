using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Listing;
using Ambrosia.Api.Models;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Backlog;

/// <summary>
/// The configured user's Backlog, narrowed, searched and ordered by whatever
/// the query string asks for, in the database (ADR-0011). Unpaged: one
/// person's Backlog is a screenful or two, not a dataset. With no parameters
/// it is every entry, priority first and the longest-waiting first within
/// each; the footer and Search use it, and neither depends on its order.
///
/// The parameters arrive raw, exactly as the query string had them, and mean
/// whatever <see cref="BacklogList.Vocabulary"/> says they mean.
/// </summary>
public sealed record ListBacklog(IReadOnlyDictionary<string, string[]> Parameters)
    : IQuery<IReadOnlyList<BacklogEntryResponse>>;

/// <summary>
/// Everything the Backlog's query string may say, in one place: the browser's
/// URL writes the same parameters (ADR-0011), and the contract's descriptions
/// are these. Names are the Reviews list's where the field is the same one.
/// </summary>
internal static class BacklogList
{
    public static ListVocabulary<BacklogEntry> Vocabulary { get; } = new(
        filters:
        [
            ListFilters.Exact<BacklogEntry>(
                "artist",
                e => e.Project.Artist,
                emptyAllowed: false,
                "Exact credited artists, comma-separated; a leading ! means \"is not\". \\ escapes a comma, ! or \\ in a name.",
                value => $"'{value}' is not an artist filter. Use names separated by commas, with ! for \"is not\" and \\ before a comma, ! or \\ in a name."),
            ListFilters.Containing<BacklogEntry>(
                "title",
                e => e.Project.Title,
                "Part of the title, ignoring case; a leading ! means \"is not\". \\ escapes a comma, ! or \\ in it.",
                value => $"'{value}' is not a title filter. Use part of a title, with ! for \"is not\" and \\ before a comma, ! or \\ in it."),

            // Derived, never stored, so the query derives it the way a row does.
            ListFilters.Exact(
                "type",
                DisplayType.Of((BacklogEntry e) => e.Project, displayed => displayed),
                emptyAllowed: false,
                "Exact display types (Mixtape, not Mixtape/Street), comma-separated; a leading ! means \"is not\". \\ escapes a comma, ! or \\ in a type.",
                value => $"'{value}' is not a type filter. Use types separated by commas, with ! for \"is not\" and \\ before a comma, ! or \\ in a type."),
            ListFilters.Years<BacklogEntry>(
                "released",
                e => e.Project.FirstReleaseDate,
                "A range of first-release years, each end included: 1990.., ..1999 or 1990..1999.",
                value => $"'{value}' is not a release year filter. Use four-digit years as 1990.., ..1999 or 1990..1999."),
            ListFilters.Among<BacklogEntry>(
                "genre",
                e => e.Project.Genres,
                "Exact genres, comma-separated, matching a Project with any of them; a leading ! means \"is not\". \\ escapes a comma, ! or \\ in a genre.",
                value => $"'{value}' is not a genre filter. Use genres separated by commas, with ! for \"is not\" and \\ before a comma, ! or \\ in a genre."),

            // No Recommender is the empty string rather than null, so "is not"
            // keeps those entries unless "none", the empty value, is listed.
            ListFilters.Exact<BacklogEntry>(
                "recommender",
                e => e.Recommender,
                emptyAllowed: true,
                "Exact recommenders, comma-separated, an empty one meaning none; a leading ! means \"is not\". \\ escapes a comma, ! or \\ in a value.",
                value => $"'{value}' is not a recommender filter. Use values separated by commas, empty for none, with ! for \"is not\" and \\ before a comma, ! or \\ in a value."),
            ListFilters.Days<BacklogEntry>(
                "added",
                e => e.DateAdded,
                "A range of days added, YYYY-MM-DD in UTC, each end included: 2026-01-01.., ..2026-03-31 or 2026-01-01..2026-03-31.",
                value => $"'{value}' is not a date added filter. Use YYYY-MM-DD dates as 2026-01-01.., ..2026-03-31 or 2026-01-01..2026-03-31."),

            ListFilters.Dates<BacklogEntry>(
                "recommended",
                e => e.DateRecommended,
                "A range of days recommended, YYYY-MM-DD, each end included: 2026-01-01.., ..2026-03-31 or 2026-01-01..2026-03-31. An entry with none is in no range.",
                value => $"'{value}' is not a date recommended filter. Use YYYY-MM-DD dates as 2026-01-01.., ..2026-03-31 or 2026-01-01..2026-03-31."),

            // Only the reviewer's own Review counts: the Project is shared.
            ListFilters.YesNo<BacklogEntry>(
                "reviewed",
                e => e.Project.Reviews.Any(r => r.UserId == e.UserId),
                "yes or no: whether the reviewer has a Review of the Project, so a Redux Review or a first listen."),
            ListFilters.YesNo<BacklogEntry>(
                "priority",
                e => e.Priority,
                "yes or no: whether the entry is a priority."),

            // What a reviewer remembers of an entry: who made it, what it is
            // called and who said to listen.
            ListFilters.Search<BacklogEntry>(
                "q",
                e => e.Project.Artist + " " + e.Project.Title + " " + e.Recommender,
                "Free text found in the artist, title or recommender, ignoring case."),
        ],

        // Text keys ignore case and an empty value is the lowest, as the
        // Reviews list's do.
        sorts:
        [
            // The Backlog's own order: what the reviewer most wants to hear,
            // the longest-waiting first, whichever end priority is put at. No
            // other sort pins priority; this one is the only one that says so.
            new ListSort<BacklogEntry>("priority", e => e.Priority)
            {
                Then = [(e => e.DateAdded, false), (e => e.Id, false)],
            },

            // Two added in the same instant still come in the same order every
            // time; every other key falls back to the date added.
            new ListSort<BacklogEntry>("added", e => e.DateAdded) { Then = [(e => e.Id, false)] },
            new ListSort<BacklogEntry>("artist", e => e.Project.Artist.ToLower()),
            new ListSort<BacklogEntry>("title", e => e.Project.Title.ToLower()),
            new ListSort<BacklogEntry>(
                "type",
                DisplayType.Of((BacklogEntry e) => e.Project, displayed => (object?)(displayed ?? string.Empty).ToLower())),

            // Partial dates in one shape, so text order is date order.
            new ListSort<BacklogEntry>("released", e => e.Project.FirstReleaseDate ?? string.Empty),

            // By the first genre, the one the catalogue has the most votes for.
            new ListSort<BacklogEntry>(
                "genre",
                e => e.Project.Genres.Count == 0 ? string.Empty : e.Project.Genres[0].ToLower()),
            new ListSort<BacklogEntry>("recommender", e => e.Recommender.ToLower()),

            // No day is the lowest, as empty text is.
            new ListSort<BacklogEntry>("recommended", e => e.DateRecommended ?? DateOnly.MinValue),
        ],
        defaultSort: "-priority",
        tiebreak: (e => e.DateAdded, false),
        sortNote: "Yes is higher than no.");
}

public sealed class ListBacklogValidator : AbstractValidator<ListBacklog>
{
    public ListBacklogValidator()
    {
        // Over the whole dictionary rather than each entry, so a failure is
        // keyed by the parameter's own name and not by its index.
        RuleFor(request => request.Parameters).Custom((parameters, context) =>
            BacklogList.Vocabulary.Validate(parameters, (name, message) => context.AddFailure(name, message)));
    }
}

internal sealed class BacklogToList : Specification<BacklogEntry>
{
    public BacklogToList(Guid userId, Action<ISpecificationBuilder<BacklogEntry>> narrowAndSort)
    {
        Query.Where(e => e.UserId == userId);

        narrowAndSort(Query);

        // Every row shows its Project's facts.
        Query.Include(e => e.Project);
        Query.AsNoTracking();
    }
}

/// <summary>
/// Every Review the user has of a backlogged Project, read in one go rather
/// than one per row, and joined to its entry in memory on the Project.
/// </summary>
internal sealed class ReviewsOfBacklog : Specification<Review>
{
    public ReviewsOfBacklog(Guid[] projectIds, Guid userId)
    {
        Query.Where(r => r.UserId == userId && projectIds.Contains(r.ProjectId));
        Query.AsNoTracking();
    }
}

public sealed class ListBacklogHandler(
    IBacklogRepository backlog,
    IReviewRepository reviews,
    AmbrosiaOptions options) : IHandler<ListBacklog, IReadOnlyList<BacklogEntryResponse>>
{
    public async Task<Result<IReadOnlyList<BacklogEntryResponse>>> HandleAsync(
        ListBacklog request,
        CancellationToken cancellationToken)
    {
        // The validator has already refused anything that does not parse.
        var entries = await backlog.ListAsync(
            new BacklogToList(options.UserId, BacklogList.Vocabulary.Read(request.Parameters)),
            cancellationToken);

        var reviewed = (await reviews.ListAsync(
                new ReviewsOfBacklog([.. entries.Select(e => e.ProjectId)], options.UserId),
                cancellationToken))
            .ToDictionary(review => review.ProjectId);

        return entries
            .Select(entry => BacklogEntryResponse.From(entry, reviewed.GetValueOrDefault(entry.ProjectId)))
            .ToArray();
    }
}
