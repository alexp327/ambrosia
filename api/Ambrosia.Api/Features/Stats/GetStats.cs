using System.Globalization;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Models;
using Ardalis.Specification;
using FluentValidation;

namespace Ambrosia.Api.Features.Stats;

/// <summary>
/// What the current User's Reviews add up to: how they rate, how much they
/// review, and whose recommendations they like, for all time or the one year
/// asked for. Its own endpoint rather than sums over the Reviews list in the
/// browser, because no screen reads a whole list (ADR-0015).
///
/// The year is of the date reviewed, and arrives as the query string had it.
///
/// Every number the page shows opens the Reviews list filtered to it, so each
/// is counted the way the list's filters match: names exactly as stored, a year
/// or month as its first to last day, a decade as its years.
/// </summary>
public sealed record GetStats(string? Year) : IQuery<StatsResponse>;

/// <summary>
/// <see cref="Year"/> is the one these are for, none being all time, so a page
/// still showing the last answer while the next loads says what it is showing.
/// <see cref="Years"/> is every year with a Review, newest first, whichever was
/// asked for: what there is to pick from.
///
/// Averages are to one decimal and rounded here, half up, so nothing downstream
/// rounds them again. There is none when there are no Reviews.
/// </summary>
public sealed record StatsResponse(
    int? Year,
    IReadOnlyList<int> Years,
    int Reviews,
    decimal? AverageRating,
    int OwnedPhysically,
    IReadOnlyList<RatingCount> Ratings,
    IReadOnlyList<PeriodCount> Periods,
    IReadOnlyList<TopRatedReview> TopRated,
    NameRankings Artists,
    NameRankings Recommenders,
    int WithoutRecommender,
    IReadOnlyList<DecadeStanding> Decades,
    int WithoutReleaseDate);

/// <summary>Every rating from 1 to 10 has one, given or not.</summary>
public sealed record RatingCount(int Rating, int Reviews);

/// <summary>
/// How many Reviews were written in a stretch of time. For all time a stretch
/// is a year and has no month, from the first year reviewed to the latest; for
/// one year it is each of the twelve months. Empty ones are included, because a
/// gap is part of the answer.
/// </summary>
public sealed record PeriodCount(int Year, int? Month, int Reviews);

/// <summary>What a cover on the page shows, and the Review it opens.</summary>
public sealed record TopRatedReview(Guid Id, string Title, string Artist, string? CoverArtUrl, int Rating);

/// <summary>The same names ranked both ways, so switching between them asks for nothing.</summary>
public sealed record NameRankings(NameRanking MostReviewed, NameRanking HighestAverage);

/// <summary>
/// Everyone with at least <see cref="Minimum"/> Reviews, best first. The
/// minimum is sent because the page states it.
/// </summary>
public sealed record NameRanking(int Minimum, IReadOnlyList<NameStanding> Standings);

public sealed record NameStanding(string Name, int Reviews, decimal AverageRating);

/// <summary><see cref="Decade"/> is its first year: 1990 for the 1990s.</summary>
public sealed record DecadeStanding(int Decade, int Reviews, decimal AverageRating);

public sealed class GetStatsValidator : AbstractValidator<GetStats>
{
    public GetStatsValidator() =>
        RuleFor(request => request.Year)
            .Matches(@"\A[0-9]{4}\z")
            .WithMessage(request => $"'{request.Year}' is not a year. Use four digits, as 2026, or leave it out for all time.");
}

internal sealed class ReviewsToAddUp : Specification<Review>
{
    public ReviewsToAddUp(Guid userId)
    {
        Query.Where(r => r.UserId == userId);

        // The artist, the release date and the cover are the Project's.
        Query.Include(r => r.Project);

        Query.AsNoTracking();
    }
}

public sealed class GetStatsHandler(IReviewRepository reviews, ICurrentUser user) : IHandler<GetStats, StatsResponse>
{
    private const int TopRatedShown = 6;

    /// <summary>One Review of an artist says nothing about the artist.</summary>
    private const int FewestToListAnArtist = 2;

    public async Task<Result<StatsResponse>> HandleAsync(GetStats request, CancellationToken cancellationToken)
    {
        // Whole Reviews, added up in memory: projection specifications are
        // forbidden (ADR-0007), and one user's Reviews are a few hundred rows.
        // Every year's, because the years to pick from are read off them too.
        var all = await reviews.ListAsync(new ReviewsToAddUp(user.Id), cancellationToken);

        int? year = request.Year is null ? null : int.Parse(request.Year, CultureInfo.InvariantCulture);
        var counted = year is null ? all : [.. all.Where(review => review.DateReviewed.Year == year)];

        // So that one 10 doesn't top the list. A year holds fewer Reviews.
        var fewestToAverage = year is null ? 3 : 2;

        var recommended = counted.Where(review => review.Recommender.Length > 0).ToArray();
        var dated = counted.Where(review => DecadeOf(review.Project) is not null).ToArray();

        return new StatsResponse(
            year,
            [.. all.Select(review => review.DateReviewed.Year).Distinct().OrderDescending()],
            counted.Count,
            counted.Count == 0 ? null : Rounded(Average(counted)),
            counted.Count(review => review.OwnedPhysically),
            RatingsOf(counted),
            year is { } months ? MonthsOf(months, counted) : YearsOf(counted),
            TopRatedOf(counted),
            RankingsOf(counted, review => review.Project.Artist, FewestToListAnArtist, fewestToAverage),
            RankingsOf(recommended, review => review.Recommender, 1, fewestToAverage),
            counted.Count - recommended.Length,
            [
                .. dated
                    .GroupBy(review => DecadeOf(review.Project)!.Value)
                    .OrderByDescending(decade => decade.Key)
                    .Select(decade => new DecadeStanding(decade.Key, decade.Count(), Rounded(Average(decade)))),
            ],
            counted.Count - dated.Length);
    }

    private static RatingCount[] RatingsOf(IReadOnlyList<Review> reviews) =>
    [
        .. Enumerable.Range(1, 10).Select(rating =>
            new RatingCount(rating, reviews.Count(review => review.Rating == rating))),
    ];

    private static PeriodCount[] YearsOf(IReadOnlyList<Review> reviews)
    {
        if (reviews.Count == 0)
        {
            return [];
        }

        var byYear = reviews.CountBy(review => review.DateReviewed.Year).ToDictionary();
        var first = byYear.Keys.Min();

        return
        [
            .. Enumerable.Range(first, byYear.Keys.Max() - first + 1).Select(year =>
                new PeriodCount(year, null, byYear.GetValueOrDefault(year))),
        ];
    }

    private static PeriodCount[] MonthsOf(int year, IReadOnlyList<Review> reviews) =>
    [
        .. Enumerable.Range(1, 12).Select(month =>
            new PeriodCount(year, month, reviews.Count(review => review.DateReviewed.Month == month))),
    ];

    private static TopRatedReview[] TopRatedOf(IReadOnlyList<Review> reviews) =>
    [
        .. reviews
            .OrderByDescending(review => review.Rating)
            .ThenByDescending(review => review.DateReviewed)
            // As the list ends its sorts, so two of one day never swap places.
            .ThenBy(review => review.Id)
            .Take(TopRatedShown)
            .Select(review => new TopRatedReview(
                review.Id,
                review.Project.Title,
                review.Project.Artist,
                review.Project.CoverArtUrl,
                review.Rating)),
    ];

    /// <summary>
    /// Ties go to the other measure, then to the name in the order a list sorts
    /// it: ignoring case. Compared by the average itself, not the rounded one.
    /// </summary>
    private static NameRankings RankingsOf(
        IReadOnlyList<Review> reviews,
        Func<Review, string> nameOf,
        int fewestToList,
        int fewestToAverage)
    {
        var named = reviews
            .GroupBy(nameOf, StringComparer.Ordinal)
            .Select(group => (Name: group.Key, Reviews: group.Count(), Average: Average(group)))
            .OrderBy(one => one.Name.ToLowerInvariant(), StringComparer.Ordinal)
            .ThenBy(one => one.Name, StringComparer.Ordinal)
            .ToArray();

        // Sorting is stable, so the names' own order settles what is left.
        return new NameRankings(
            Ranking(fewestToList, named.OrderByDescending(one => one.Reviews).ThenByDescending(one => one.Average)),
            Ranking(fewestToAverage, named.OrderByDescending(one => one.Average).ThenByDescending(one => one.Reviews)));

        static NameRanking Ranking(int minimum, IEnumerable<(string Name, int Reviews, decimal Average)> ranked) =>
            new(minimum,
            [
                .. ranked
                    .Where(one => one.Reviews >= minimum)
                    .Select(one => new NameStanding(one.Name, one.Reviews, Rounded(one.Average))),
            ]);
    }

    /// <summary>
    /// The year is a partial date's first four characters, as the list's
    /// release year filter reads it. Anything else there is no year, so it
    /// counts as no release date rather than failing the page.
    /// </summary>
    private static int? DecadeOf(Project project) =>
        project.FirstReleaseDate is { Length: >= 4 } date
        && int.TryParse(date.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            ? year / 10 * 10
            : null;

    private static decimal Average(IEnumerable<Review> reviews) => reviews.Average(review => (decimal)review.Rating);

    private static decimal Rounded(decimal average) => Math.Round(average, 1, MidpointRounding.AwayFromZero);
}
