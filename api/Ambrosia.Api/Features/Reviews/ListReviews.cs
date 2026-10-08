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

internal enum SortKey
{
    Reviewed,
    Rating,
    Artist,
    Recommender,
    Type,
}

/// <summary>
/// One key and one direction. On the wire the key alone is ascending and a
/// leading <c>-</c> is descending, so the default, newest first, is
/// <c>-reviewed</c>. Whatever the key, ties fall back to date reviewed, newest
/// first, so the order never depends on how the database happened to read the
/// rows.
///
/// Text keys ignore case, so "dvsn" sits among the Ds, and keep a leading
/// "The", so a name sorts as it is written. An empty value is the lowest.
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
                if (name is not ("rating" or "artist" or "recommender" or "type" or "sort"))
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
                else if (name == "sort" && Sort.Parse(values[0]) is null)
                {
                    context.AddFailure(
                        name,
                        $"'{values[0]}' is not a sort. Use reviewed, rating, artist, recommender or type, with - for descending.");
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
        var sort = request.Parameters.TryGetValue("sort", out var sorts)
            ? Sort.Parse(sorts[0])!
            : Sort.Default;

        var found = await reviews.ListAsync(new ReviewsForUser(options.UserId, rating, artist, recommender, type, sort), cancellationToken);

        return found.Select(review => ReviewResponse.From(review)).ToArray();
    }
}
