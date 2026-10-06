using System.Globalization;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// The configured user's Reviews, narrowed by whatever the query string asks
/// for and filtered in the database, not the browser (ADR-0011). Still unpaged:
/// every match in one response. With no parameters it is every Review, which is
/// what the footer, the Crate count and the Redux Queue rely on.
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
/// Shape only, and nothing passes silently: an unknown parameter, a repeated
/// one or a value that does not parse is an error naming that parameter.
/// ADR-0008, ADR-0011.
/// </summary>
public sealed class ListReviewsValidator : AbstractValidator<ListReviews>
{
    public ListReviewsValidator()
    {
        RuleForEach(request => request.Parameters).Custom((parameter, context) =>
        {
            var (name, values) = (parameter.Key, parameter.Value);

            if (name != "rating")
            {
                context.AddFailure(name, $"'{name}' is not something the list can be filtered by.");
            }
            else if (values.Length != 1)
            {
                context.AddFailure(name, $"'{name}' can only be given once.");
            }
            else if (RatingFilter.Parse(values[0]) is null)
            {
                context.AddFailure(
                    name,
                    $"'{values[0]}' is not a rating filter. Use ratings from 1 to 10, as 9,10 or 4..6, with ! for \"is not\".");
            }
        });
    }
}

internal sealed class ReviewsForUser : Specification<Review>
{
    public ReviewsForUser(Guid userId, RatingFilter? rating)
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

        // The list screen shows artist, title and year on every row, so the
        // Project comes with the Review rather than in a request per row.
        Query.Include(r => r.Project);
        Query.OrderByDescending(r => r.DateReviewed);
        Query.AsNoTracking();
    }
}

public sealed class ListReviewsHandler(IReviewRepository reviews, AmbrosiaOptions options)
    : IHandler<ListReviews, IReadOnlyList<ReviewResponse>>
{
    public async Task<Result<IReadOnlyList<ReviewResponse>>> HandleAsync(
        ListReviews request,
        CancellationToken cancellationToken)
    {
        // The validator has already refused anything that does not parse.
        var rating = request.Parameters.TryGetValue("rating", out var values)
            ? RatingFilter.Parse(values[0])
            : null;

        var found = await reviews.ListAsync(new ReviewsForUser(options.UserId, rating), cancellationToken);

        return found.Select(review => ReviewResponse.From(review)).ToArray();
    }
}
