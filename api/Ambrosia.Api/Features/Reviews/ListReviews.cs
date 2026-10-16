using System.Globalization;
using System.Linq.Expressions;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Listing;
using Ambrosia.Api.Models;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// The configured user's Reviews, narrowed, searched and ordered by whatever
/// the query string asks for, in the database rather than the browser
/// (ADR-0011), one page at a time: a page and a size are required, and the
/// response counts every match beside the page's rows (ADR-0015). With only
/// those it is every Review, newest first.
///
/// The parameters arrive raw, exactly as the query string had them, and mean
/// whatever <see cref="ReviewList.Vocabulary"/> says they mean.
///
/// The request carries no user identifier. Identity comes from configuration in
/// the handler, so there is no shape in which a client could supply one.
/// </summary>
public sealed record ListReviews(IReadOnlyDictionary<string, string[]> Parameters)
    : IQuery<ListPage<ReviewResponse>>;

/// <summary>
/// Which Ratings a Review may have, or must not have. Ratings are whole numbers
/// from 1 to 10, so a range is just its members spelled out, and every rating
/// filter is one set test in the query.
///
/// On the wire: <c>9,10</c> for exact values, <c>7..</c>, <c>..6</c> and
/// <c>4..6</c> for ranges, and a leading <c>!</c> for "is not".
/// </summary>
internal sealed record RatingFilter(bool Excluding, IReadOnlyList<int> Ratings)
{
    public static RatingFilter? Parse(string value)
    {
        var excluding = value.StartsWith('!');
        var body = excluding ? value[1..] : value;
        var bounds = body.Split("..");

        var ratings = bounds.Length switch
        {
            1 => Each(body.Split(',')),
            2 => Between(bounds[0], bounds[1]),
            _ => null,
        };

        return ratings is null ? null : new RatingFilter(excluding, ratings);
    }

    private static int[]? Each(string[] values)
    {
        var ratings = values.Select(One).ToArray();

        return ratings.All(rating => rating is not null) ? [.. ratings.Select(rating => rating!.Value)] : null;
    }

    /// <summary>An open end runs to the edge of the scale; both open is nothing.</summary>
    private static int[]? Between(string from, string to)
    {
        if (from.Length == 0 && to.Length == 0)
        {
            return null;
        }

        var low = from.Length == 0 ? 1 : One(from);
        var high = to.Length == 0 ? 10 : One(to);

        return low is null || high is null || low > high
            ? null
            : [.. Enumerable.Range(low.Value, high.Value - low.Value + 1)];
    }

    /// <summary>
    /// No sign, no spaces: the value is either a rating as the URL writes one
    /// or it is malformed. The range is the entity's rule, not a second copy.
    /// </summary>
    private static int? One(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var rating)
        && Review.RatingWithin(rating)
            ? rating
            : null;
}

/// <summary>
/// Everything the Reviews list's query string may say, in one place: the
/// browser's URL writes the same parameters (ADR-0011), and the contract's
/// descriptions are these.
/// </summary>
internal static class ReviewList
{
    /// <summary>
    /// A join, not a column: the Review knows nothing about the Backlog, and
    /// only the reviewer's own entry counts. ADR-0012. Declared before
    /// <see cref="Vocabulary"/>, which reads it as it is initialised.
    /// </summary>
    private static readonly Expression<Func<Review, bool>> InBacklog =
        r => r.Project.BacklogEntries.Any(e => e.UserId == r.UserId);

    public static ListVocabulary<Review> Vocabulary { get; } = new(
        filters:
        [
            new ListFilter<Review>(
                "rating",
                "Exact ratings (9,10) or a range (7.., ..6, 4..6); a leading ! means \"is not\".",
                value => RatingFilter.Parse(value) is { } rating
                    ? query => query.Where(rating.Excluding
                        ? r => !rating.Ratings.Contains(r.Rating)
                        : r => rating.Ratings.Contains(r.Rating))
                    : null,
                value => $"'{value}' is not a rating filter. Use ratings from 1 to 10, as 9,10 or 4..6, with ! for \"is not\"."),
            ListFilters.Exact<Review>(
                "artist",
                r => r.Project.Artist,
                emptyAllowed: false,
                "Exact credited artists, comma-separated; a leading ! means \"is not\". \\ escapes a comma, ! or \\ in a name.",
                value => $"'{value}' is not an artist filter. Use names separated by commas, with ! for \"is not\" and \\ before a comma, ! or \\ in a name."),

            // No Recommender is the empty string rather than null, so "is not"
            // keeps those Reviews unless "none", the empty value, is listed.
            ListFilters.Exact<Review>(
                "recommender",
                r => r.Recommender,
                emptyAllowed: true,
                "Exact recommenders, comma-separated, an empty one meaning none; a leading ! means \"is not\". \\ escapes a comma, ! or \\ in a value.",
                value => $"'{value}' is not a recommender filter. Use values separated by commas, empty for none, with ! for \"is not\" and \\ before a comma, ! or \\ in a value."),

            // A Type is the one a row shows, "Mixtape" rather than
            // MusicBrainz's "Mixtape/Street". It is derived, never stored, so
            // the query derives it the way a row does.
            ListFilters.Exact(
                "type",
                DisplayType.Of((Review r) => r.Project, displayed => displayed),
                emptyAllowed: false,
                "Exact display types (Mixtape, not Mixtape/Street), comma-separated; a leading ! means \"is not\". \\ escapes a comma, ! or \\ in a type.",
                value => $"'{value}' is not a type filter. Use types separated by commas, with ! for \"is not\" and \\ before a comma, ! or \\ in a type."),

            // Matched in part, unlike the other names, because a reviewer
            // picks a title from nowhere.
            ListFilters.Containing<Review>(
                "title",
                r => r.Project.Title,
                "Part of the title, ignoring case; a leading ! means \"is not\". \\ escapes a comma, ! or \\ in it.",
                value => $"'{value}' is not a title filter. Use part of a title, with ! for \"is not\" and \\ before a comma, ! or \\ in it."),
            ListFilters.Years<Review>(
                "released",
                r => r.Project.FirstReleaseDate,
                "A range of first-release years, each end included: 1990.., ..1999 or 1990..1999.",
                value => $"'{value}' is not a release year filter. Use four-digit years as 1990.., ..1999 or 1990..1999."),
            ListFilters.Dates<Review>(
                "reviewed",
                r => r.DateReviewed,
                "A range of dates reviewed, YYYY-MM-DD, each end included: 2026-01-01.., ..2026-03-31 or 2026-01-01..2026-03-31.",
                value => $"'{value}' is not a date reviewed filter. Use YYYY-MM-DD dates as 2026-01-01.., ..2026-03-31 or 2026-01-01..2026-03-31."),

            // Named as on the Backlog, where it is the same field. ADR-0013.
            ListFilters.Dates<Review>(
                "recommended",
                r => r.DateRecommended,
                "A range of days recommended, YYYY-MM-DD, each end included: 2026-01-01.., ..2026-03-31 or 2026-01-01..2026-03-31. A Review with none is in no range.",
                value => $"'{value}' is not a date recommended filter. Use YYYY-MM-DD dates as 2026-01-01.., ..2026-03-31 or 2026-01-01..2026-03-31."),
            ListFilters.YesNo<Review>(
                "ownedPhysically",
                r => r.OwnedPhysically,
                "yes or no: whether the Project is owned in any physical format."),
            ListFilters.YesNo(
                "inBacklog",
                InBacklog,
                "yes or no: whether the reviewer has the Project in their Backlog, marked for a Redux Review."),

            // The Backlog's search over the same fields, so the two boxes find
            // the same things. ADR-0013.
            ListFilters.Search<Review>(
                "q",
                r => r.Project.Artist + " " + r.Project.Title + " " + r.Recommender,
                "Free text found in the artist, title or recommender, ignoring case."),
        ],

        // Text keys ignore case, so "dvsn" sits among the Ds, and keep a
        // leading "The", so a name sorts as it is written. An empty value is
        // the lowest. False is before true, so a yes is higher than a no.
        sorts:
        [
            new ListSort<Review>("reviewed", r => r.DateReviewed),
            new ListSort<Review>("rating", r => r.Rating),

            // Within one artist the list reads like a discography whichever
            // way the artists run: oldest release first, an undated one
            // oldest of all.
            new ListSort<Review>("artist", r => r.Project.Artist.ToLower())
            {
                Then = [(r => r.Project.FirstReleaseDate ?? string.Empty, false)],
            },
            new ListSort<Review>("recommender", r => r.Recommender.ToLower()),

            // No day is the lowest, as empty text is.
            new ListSort<Review>("recommended", r => r.DateRecommended ?? DateOnly.MinValue),

            // No type is the empty string, so it is the lowest of all.
            new ListSort<Review>(
                "type",
                DisplayType.Of((Review r) => r.Project, displayed => (object?)(displayed ?? string.Empty).ToLower())),
            new ListSort<Review>("title", r => r.Project.Title.ToLower()),

            // Release dates are partial text in one shape, so text order is
            // date order, and a year alone sorts before any day within it.
            new ListSort<Review>("released", r => r.Project.FirstReleaseDate ?? string.Empty),
            new ListSort<Review>("ownedPhysically", r => r.OwnedPhysically),
            new ListSort<Review>("inBacklog", Splice.Into(InBacklog, (bool inBacklog) => (object?)inBacklog)),
        ],
        defaultSort: "-reviewed",
        tiebreak: (r => r.DateReviewed, true),
        id: r => r.Id,
        paged: true,
        sortNote: "Yes is higher than no.");
}

public sealed class ListReviewsValidator : AbstractValidator<ListReviews>
{
    public ListReviewsValidator()
    {
        // Over the whole dictionary rather than each entry, so a failure is
        // keyed by the parameter's own name and not by its index.
        RuleFor(request => request.Parameters).Custom((parameters, context) =>
            ReviewList.Vocabulary.Validate(parameters, (name, message) => context.AddFailure(name, message)));
    }
}

internal sealed class ReviewsForUser : Specification<Review>
{
    public ReviewsForUser(Guid userId, Action<ISpecificationBuilder<Review>> narrowAndSort)
    {
        Query.Where(r => r.UserId == userId);

        narrowAndSort(Query);

        // The list screen shows artist, title and year on every row, so the
        // Project comes with the Review rather than in a request per row.
        Query.Include(r => r.Project);

        Query.AsNoTracking();
    }
}

/// <summary>
/// The reviewer's Backlog Entries for the listed Projects, read in one go
/// rather than one per row, and joined to their Reviews in memory.
/// </summary>
internal sealed class BacklogEntriesOfReviewed : Specification<BacklogEntry>
{
    public BacklogEntriesOfReviewed(Guid[] projectIds, Guid userId)
    {
        Query.Where(e => e.UserId == userId && projectIds.Contains(e.ProjectId));
        Query.AsNoTracking();
    }
}

public sealed class ListReviewsHandler(
    IReviewRepository reviews,
    IBacklogRepository backlog,
    AmbrosiaOptions options) : IHandler<ListReviews, ListPage<ReviewResponse>>
{
    public async Task<Result<ListPage<ReviewResponse>>> HandleAsync(
        ListReviews request,
        CancellationToken cancellationToken)
    {
        // The validator has already refused anything that does not parse.
        var toList = new ReviewsForUser(options.UserId, ReviewList.Vocabulary.Read(request.Parameters));

        // The count ignores the page, so it is every match.
        var total = await reviews.CountAsync(toList, cancellationToken);
        var found = await reviews.ListAsync(toList, cancellationToken);

        var backlogged = (await backlog.ListAsync(
                new BacklogEntriesOfReviewed([.. found.Select(r => r.ProjectId)], options.UserId),
                cancellationToken))
            .Select(entry => entry.ProjectId)
            .ToHashSet();

        return new ListPage<ReviewResponse>(
            [.. found.Select(review => ReviewResponse.From(review, backlogged.Contains(review.ProjectId)))],
            total);
    }
}
