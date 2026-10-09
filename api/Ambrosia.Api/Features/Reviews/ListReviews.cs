using System.Globalization;
using System.Linq.Expressions;
using System.Text;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// The configured user's Reviews, narrowed and ordered by whatever the query
/// string asks for, in the database rather than the browser (ADR-0011). Still
/// unpaged: every match in one response. With no parameters it is every Review,
/// newest first, which is what the footer, the Crate count and the Redux Queue
/// rely on.
///
/// The parameters arrive raw, exactly as the query string had them, because
/// the browser's URL and this request share one vocabulary and a parameter
/// nobody understands must be refused rather than ignored. Typed binding would
/// drop it silently.
///
/// The request carries no user identifier. Identity comes from configuration in
/// the handler, so there is no shape in which a client could supply one.
/// </summary>
public sealed record ListReviews(IReadOnlyDictionary<string, string[]> Parameters)
    : IQuery<IReadOnlyList<ReviewResponse>>;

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
/// Which of a text field's values a Review may have, or must not have, compared
/// exactly as stored: an Artist is the whole credit, so a collaboration is not
/// its members, and a Recommender is what was typed, so "Bob" is not "bob".
///
/// On the wire: values separated by commas, with a leading <c>!</c> for "is
/// not". Names have commas in them ("Tyler, The Creator") and can open with
/// "!" ("!!!"), so a backslash escapes a comma, a "!" or another backslash.
/// An empty value is the empty field, which is how a Recommender's "none" is
/// written; an Artist is never empty, so there it is malformed.
///
/// A Type is the one a row shows, "Mixtape" rather than MusicBrainz's
/// "Mixtape/Street", and exact like the rest. A Project with no type has no
/// value to list, so "is not" keeps it.
///
/// A Title is the exception: one value, matched as part of the title and
/// ignoring case, because a reviewer remembers a name in part and picks a
/// title from nowhere. Written the same way, escapes and all, so the browser
/// has one rule to write and the list one to read.
/// </summary>
internal sealed record TextFilter(bool Excluding, IReadOnlyList<string> Values)
{
    public static TextFilter? Parse(string value, bool emptyAllowed)
    {
        var excluding = value.StartsWith('!');
        var values = new List<string>();
        var current = new StringBuilder();

        for (var i = excluding ? 1 : 0; i < value.Length; i++)
        {
            switch (value[i])
            {
                case '\\' when i + 1 < value.Length && value[i + 1] is ',' or '!' or '\\':
                    current.Append(value[++i]);
                    break;
                case '\\':
                    return null;
                case ',':
                    values.Add(current.ToString());
                    current.Clear();
                    break;
                default:
                    current.Append(value[i]);
                    break;
            }
        }

        values.Add(current.ToString());

        return emptyAllowed || values.All(text => text.Length > 0) ? new TextFilter(excluding, values) : null;
    }
}

/// <summary>
/// One end of a range or both, each end in it: a release year
/// (<c>1990..1999</c>) or a date reviewed (<c>2026-01-01..2026-03-31</c>).
/// Either end may be left open (<c>1990..</c>, <c>..1999</c>), not both. There
/// is no "is not": outside a range is two ranges, and no chip is two ranges.
///
/// A year is four digits and a date is <c>YYYY-MM-DD</c>, a whole day, because
/// that is how the URL writes them and anything else is a mistake to report.
/// </summary>
internal sealed record Range<T>(T? From, T? To)
    where T : struct, IComparable<T>
{
    public static Range<T>? Parse(string value, Func<string, T?> parseEnd)
    {
        var bounds = value.Split("..");

        if (bounds.Length != 2 || (bounds[0].Length == 0 && bounds[1].Length == 0))
        {
            return null;
        }

        var from = bounds[0].Length == 0 ? null : parseEnd(bounds[0]);
        var to = bounds[1].Length == 0 ? null : parseEnd(bounds[1]);

        var malformed = (bounds[0].Length > 0 && from is null)
            || (bounds[1].Length > 0 && to is null)
            || (from is not null && to is not null && from.Value.CompareTo(to.Value) > 0);

        return malformed ? null : new Range<T>(from, to);
    }
}

/// <summary>
/// Owned Physically or the Redux flag: <c>yes</c> or <c>no</c>, and nothing
/// else. There is no "is not", because "is not yes" is just "no".
/// </summary>
internal static class YesNo
{
    public static bool? Parse(string value) => value switch
    {
        "yes" => true,
        "no" => false,
        _ => null,
    };
}

internal static class Ranges
{
    public static Range<int>? Years(string value) => Range<int>.Parse(value, Year);

    public static Range<DateOnly>? Dates(string value) => Range<DateOnly>.Parse(value, Date);

    private static int? Year(string value) =>
        value.Length == 4 && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            ? year
            : null;

    private static DateOnly? Date(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
}

internal enum SortKey
{
    Reviewed,
    Rating,
    Artist,
    Recommender,
    Type,
    Title,
    Released,
    OwnedPhysically,
    Redux,
}

/// <summary>
/// One key and one direction. On the wire the key alone is ascending and a
/// leading <c>-</c> is descending, so the default, newest first, is
/// <c>-reviewed</c>. Whatever the key, ties fall back to date reviewed, newest
/// first, so the order never depends on how the database happened to read the
/// rows.
///
/// Text keys ignore case, so "dvsn" sits among the Ds, and keep a leading
/// "The", so a name sorts as it is written. An empty value is the lowest. A
/// yes is higher than a no, so descending puts yes first.
/// </summary>
internal sealed record Sort(SortKey Key, bool Descending)
{
    public static Sort Default { get; } = new(SortKey.Reviewed, Descending: true);

    public static Sort? Parse(string value)
    {
        var descending = value.StartsWith('-');

        SortKey? key = (descending ? value[1..] : value) switch
        {
            "reviewed" => SortKey.Reviewed,
            "rating" => SortKey.Rating,
            "artist" => SortKey.Artist,
            "recommender" => SortKey.Recommender,
            "type" => SortKey.Type,
            "title" => SortKey.Title,
            "released" => SortKey.Released,
            "ownedPhysically" => SortKey.OwnedPhysically,
            "redux" => SortKey.Redux,
            _ => null,
        };

        return key is null ? null : new Sort(key.Value, descending);
    }
}

/// <summary>
/// Shape only, and nothing passes silently: an unknown parameter, a repeated
/// one or a value that does not parse is an error naming that parameter.
/// ADR-0008, ADR-0011.
/// </summary>
public sealed class ListReviewsValidator : AbstractValidator<ListReviews>
{
    public ListReviewsValidator()
    {
        // Over the whole dictionary rather than each entry, so a failure is
        // keyed by the parameter's own name and not by its index.
        RuleFor(request => request.Parameters).Custom((parameters, context) =>
        {
            foreach (var (name, values) in parameters)
            {
                if (name is not ("rating" or "artist" or "recommender" or "type" or "title" or "released" or "reviewed" or "ownedPhysically" or "redux" or "q" or "sort"))
                {
                    context.AddFailure(name, $"'{name}' is not something the list can be filtered or sorted by.");
                }
                else if (values.Length != 1)
                {
                    context.AddFailure(name, $"'{name}' can only be given once.");
                }
                else if (name == "rating" && RatingFilter.Parse(values[0]) is null)
                {
                    context.AddFailure(
                        name,
                        $"'{values[0]}' is not a rating filter. Use ratings from 1 to 10, as 9,10 or 4..6, with ! for \"is not\".");
                }
                else if (name == "artist" && TextFilter.Parse(values[0], emptyAllowed: false) is null)
                {
                    context.AddFailure(
                        name,
                        $"'{values[0]}' is not an artist filter. Use names separated by commas, with ! for \"is not\" and \\ before a comma, ! or \\ in a name.");
                }
                else if (name == "recommender" && TextFilter.Parse(values[0], emptyAllowed: true) is null)
                {
                    context.AddFailure(
                        name,
                        $"'{values[0]}' is not a recommender filter. Use values separated by commas, empty for none, with ! for \"is not\" and \\ before a comma, ! or \\ in a value.");
                }
                else if (name == "type" && TextFilter.Parse(values[0], emptyAllowed: false) is null)
                {
                    context.AddFailure(
                        name,
                        $"'{values[0]}' is not a type filter. Use types separated by commas, with ! for \"is not\" and \\ before a comma, ! or \\ in a type.");
                }
                else if (name == "title" && TextFilter.Parse(values[0], emptyAllowed: false) is not { Values.Count: 1 })
                {
                    context.AddFailure(
                        name,
                        $"'{values[0]}' is not a title filter. Use part of a title, with ! for \"is not\" and \\ before a comma, ! or \\ in it.");
                }
                else if (name == "released" && Ranges.Years(values[0]) is null)
                {
                    context.AddFailure(
                        name,
                        $"'{values[0]}' is not a release year filter. Use four-digit years as 1990.., ..1999 or 1990..1999.");
                }
                else if (name == "reviewed" && Ranges.Dates(values[0]) is null)
                {
                    context.AddFailure(
                        name,
                        $"'{values[0]}' is not a date reviewed filter. Use YYYY-MM-DD dates as 2026-01-01.., ..2026-03-31 or 2026-01-01..2026-03-31.");
                }
                else if (name is "ownedPhysically" or "redux" && YesNo.Parse(values[0]) is null)
                {
                    context.AddFailure(name, $"'{values[0]}' is not a yes or no filter. Use yes or no.");
                }
                // The browser trims what was typed, so spaces either side
                // are a hand-written URL that would match differently here
                // than it reads there.
                else if (name == "q" && (values[0].Trim().Length == 0 || values[0].Trim() != values[0]))
                {
                    context.AddFailure(
                        name,
                        $"'{values[0]}' is not a search. Use the text to find, with no spaces either side; leave q out to search for nothing.");
                }
                else if (name == "sort" && Sort.Parse(values[0]) is null)
                {
                    context.AddFailure(
                        name,
                        $"'{values[0]}' is not a sort. Use reviewed, rating, artist, recommender, type, title, released, ownedPhysically or redux, with - for descending.");
                }
            }
        });
    }
}

internal sealed class ReviewsForUser : Specification<Review>
{
    public ReviewsForUser(
        Guid userId,
        RatingFilter? rating,
        TextFilter? artist,
        TextFilter? recommender,
        TextFilter? type,
        TextFilter? title,
        Range<int>? released,
        Range<DateOnly>? reviewed,
        bool? ownedPhysically,
        bool? redux,
        string? search,
        Sort sort)
    {
        Query.Where(r => r.UserId == userId);

        if (rating is { Excluding: false })
        {
            Query.Where(r => rating.Ratings.Contains(r.Rating));
        }
        else if (rating is { Excluding: true })
        {
            Query.Where(r => !rating.Ratings.Contains(r.Rating));
        }

        if (artist is { Excluding: false })
        {
            Query.Where(r => artist.Values.Contains(r.Project.Artist));
        }
        else if (artist is { Excluding: true })
        {
            Query.Where(r => !artist.Values.Contains(r.Project.Artist));
        }

        // No Recommender is the empty string rather than null, so "is not"
        // keeps those Reviews unless "none", the empty value, is listed.
        if (recommender is { Excluding: false })
        {
            Query.Where(r => recommender.Values.Contains(r.Recommender));
        }
        else if (recommender is { Excluding: true })
        {
            Query.Where(r => !recommender.Values.Contains(r.Recommender));
        }

        // Type is derived, never stored, so the query derives it the way a row
        // does. A Project with no type is in no list of types, so "is not"
        // keeps it.
        if (type is { Excluding: false })
        {
            Query.Where(DisplayType.Of((Review r) => r.Project, displayed => type.Values.Contains(displayed!)));
        }
        else if (type is { Excluding: true })
        {
            Query.Where(DisplayType.Of((Review r) => r.Project, displayed => !type.Values.Contains(displayed!)));
        }

        // Part of the title, ignoring case. Contains rather than LIKE, so a "%"
        // or "_" in what was typed is itself and not a wildcard.
        if (title is { Excluding: false })
        {
            var part = title.Values[0].ToLower();
            Query.Where(r => r.Project.Title.ToLower().Contains(part));
        }
        else if (title is { Excluding: true })
        {
            var part = title.Values[0].ToLower();
            Query.Where(r => !r.Project.Title.ToLower().Contains(part));
        }

        // A release date is partial text ("1994", "1994-09", "1994-09-13"), so
        // the year is its first four characters, compared as text: four digits
        // order the same either way. A Project with no date has no year in any
        // range.
        if (released?.From is { } fromYear)
        {
            var from = fromYear.ToString("D4", CultureInfo.InvariantCulture);
            Query.Where(r => r.Project.FirstReleaseDate != null
                && string.Compare(r.Project.FirstReleaseDate.Substring(0, 4), from) >= 0);
        }

        if (released?.To is { } toYear)
        {
            var to = toYear.ToString("D4", CultureInfo.InvariantCulture);
            Query.Where(r => r.Project.FirstReleaseDate != null
                && string.Compare(r.Project.FirstReleaseDate.Substring(0, 4), to) <= 0);
        }

        if (reviewed?.From is { } fromDate)
        {
            Query.Where(r => r.DateReviewed >= fromDate);
        }

        if (reviewed?.To is { } toDate)
        {
            Query.Where(r => r.DateReviewed <= toDate);
        }

        if (ownedPhysically is { } owned)
        {
            Query.Where(r => r.OwnedPhysically == owned);
        }

        if (redux is { } flagged)
        {
            Query.Where(r => r.NeedsReduxReview == flagged);
        }

        // Search is the one text taken as typed, with nothing to escape: it is
        // never a list of values and has no "is not". Contains for the same
        // reason as Title.
        if (search is not null)
        {
            var part = search.ToLower();
            Query.Where(r => r.Project.Artist.ToLower().Contains(part) || r.Project.Title.ToLower().Contains(part));
        }

        // The list screen shows artist, title and year on every row, so the
        // Project comes with the Review rather than in a request per row.
        Query.Include(r => r.Project);

        switch (sort)
        {
            case { Key: SortKey.Reviewed, Descending: true }:
                Query.OrderByDescending(r => r.DateReviewed);
                break;
            case { Key: SortKey.Reviewed, Descending: false }:
                Query.OrderBy(r => r.DateReviewed);
                break;
            case { Key: SortKey.Rating, Descending: true }:
                Query.OrderByDescending(r => r.Rating).ThenByDescending(r => r.DateReviewed);
                break;
            case { Key: SortKey.Rating, Descending: false }:
                Query.OrderBy(r => r.Rating).ThenByDescending(r => r.DateReviewed);
                break;

            // Within one artist the list reads like a discography whichever way
            // the artists run: oldest release first, an undated one oldest of all.
            case { Key: SortKey.Artist, Descending: true }:
                Query.OrderByDescending(r => r.Project.Artist.ToLower())
                    .ThenBy(r => r.Project.FirstReleaseDate ?? string.Empty)
                    .ThenByDescending(r => r.DateReviewed);
                break;
            case { Key: SortKey.Artist, Descending: false }:
                Query.OrderBy(r => r.Project.Artist.ToLower())
                    .ThenBy(r => r.Project.FirstReleaseDate ?? string.Empty)
                    .ThenByDescending(r => r.DateReviewed);
                break;
            case { Key: SortKey.Recommender, Descending: true }:
                Query.OrderByDescending(r => r.Recommender.ToLower()).ThenByDescending(r => r.DateReviewed);
                break;
            case { Key: SortKey.Recommender, Descending: false }:
                Query.OrderBy(r => r.Recommender.ToLower()).ThenByDescending(r => r.DateReviewed);
                break;
            case { Key: SortKey.Type, Descending: true }:
                Query.OrderByDescending(TypeKey).ThenByDescending(r => r.DateReviewed);
                break;
            case { Key: SortKey.Type, Descending: false }:
                Query.OrderBy(TypeKey).ThenByDescending(r => r.DateReviewed);
                break;
            case { Key: SortKey.Title, Descending: true }:
                Query.OrderByDescending(r => r.Project.Title.ToLower()).ThenByDescending(r => r.DateReviewed);
                break;
            case { Key: SortKey.Title, Descending: false }:
                Query.OrderBy(r => r.Project.Title.ToLower()).ThenByDescending(r => r.DateReviewed);
                break;

            // Release dates are partial text in one shape, so text order is
            // date order, and a year alone sorts before any day within it.
            case { Key: SortKey.Released, Descending: true }:
                Query.OrderByDescending(r => r.Project.FirstReleaseDate ?? string.Empty)
                    .ThenByDescending(r => r.DateReviewed);
                break;
            case { Key: SortKey.Released, Descending: false }:
                Query.OrderBy(r => r.Project.FirstReleaseDate ?? string.Empty)
                    .ThenByDescending(r => r.DateReviewed);
                break;

            // False before true, so ascending is no first.
            case { Key: SortKey.OwnedPhysically, Descending: true }:
                Query.OrderByDescending(r => r.OwnedPhysically).ThenByDescending(r => r.DateReviewed);
                break;
            case { Key: SortKey.OwnedPhysically, Descending: false }:
                Query.OrderBy(r => r.OwnedPhysically).ThenByDescending(r => r.DateReviewed);
                break;
            case { Key: SortKey.Redux, Descending: true }:
                Query.OrderByDescending(r => r.NeedsReduxReview).ThenByDescending(r => r.DateReviewed);
                break;
            case { Key: SortKey.Redux, Descending: false }:
                Query.OrderBy(r => r.NeedsReduxReview).ThenByDescending(r => r.DateReviewed);
                break;
        }

        Query.AsNoTracking();
    }

    /// <summary>No type is the empty string, so it is the lowest of all.</summary>
    private static readonly Expression<Func<Review, object?>> TypeKey =
        DisplayType.Of((Review r) => r.Project, displayed => (object?)(displayed ?? string.Empty).ToLower());
}

public sealed class ListReviewsHandler(IReviewRepository reviews, AmbrosiaOptions options)
    : IHandler<ListReviews, IReadOnlyList<ReviewResponse>>
{
    public async Task<Result<IReadOnlyList<ReviewResponse>>> HandleAsync(
        ListReviews request,
        CancellationToken cancellationToken)
    {
        // The validator has already refused anything that does not parse.
        var rating = request.Parameters.TryGetValue("rating", out var ratings)
            ? RatingFilter.Parse(ratings[0])
            : null;
        var artist = request.Parameters.TryGetValue("artist", out var artists)
            ? TextFilter.Parse(artists[0], emptyAllowed: false)
            : null;
        var recommender = request.Parameters.TryGetValue("recommender", out var recommenders)
            ? TextFilter.Parse(recommenders[0], emptyAllowed: true)
            : null;
        var type = request.Parameters.TryGetValue("type", out var types)
            ? TextFilter.Parse(types[0], emptyAllowed: false)
            : null;
        var title = request.Parameters.TryGetValue("title", out var titles)
            ? TextFilter.Parse(titles[0], emptyAllowed: false)
            : null;
        var released = request.Parameters.TryGetValue("released", out var years)
            ? Ranges.Years(years[0])
            : null;
        var reviewed = request.Parameters.TryGetValue("reviewed", out var dates)
            ? Ranges.Dates(dates[0])
            : null;
        var ownedPhysically = request.Parameters.TryGetValue("ownedPhysically", out var owned)
            ? YesNo.Parse(owned[0])
            : null;
        var redux = request.Parameters.TryGetValue("redux", out var flagged)
            ? YesNo.Parse(flagged[0])
            : null;
        var search = request.Parameters.TryGetValue("q", out var searches)
            ? searches[0]
            : null;
        var sort = request.Parameters.TryGetValue("sort", out var sorts)
            ? Sort.Parse(sorts[0])!
            : Sort.Default;

        var found = await reviews.ListAsync(
            new ReviewsForUser(
                options.UserId, rating, artist, recommender, type, title, released, reviewed, ownedPhysically, redux, search, sort),
            cancellationToken);

        return found.Select(review => ReviewResponse.From(review)).ToArray();
    }
}
