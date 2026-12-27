using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Models;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class StatsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private AmbrosiaApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _factory = new AmbrosiaApiFactory(await postgres.CreateMigratedDatabaseAsync());
        _client = _factory.CreateClientFor(AmbrosiaApiFactory.DefaultClerkUserId);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Say_there_is_nothing_before_anything_is_reviewed()
    {
        var stats = await StatsAsync();

        Assert.Equal(JsonValueKind.Null, stats.GetProperty("year").ValueKind);
        Assert.Empty(stats.GetProperty("years").EnumerateArray());
        Assert.Equal(0, stats.GetProperty("reviews").GetInt32());
        Assert.Equal(JsonValueKind.Null, stats.GetProperty("averageRating").ValueKind);
        Assert.Equal(0, stats.GetProperty("ownedPhysically").GetInt32());
        Assert.Equal(Enumerable.Range(1, 10).Select(rating => (rating, 0)), RatingsOf(stats));
        Assert.Empty(stats.GetProperty("periods").EnumerateArray());
        Assert.Empty(stats.GetProperty("topRated").EnumerateArray());
        Assert.Empty(RankingOf(stats, "artists", "mostReviewed"));
        Assert.Empty(RankingOf(stats, "recommenders", "highestAverage"));
        Assert.Empty(DecadesOf(stats));
    }

    [Fact]
    public async Task Total_every_review_for_all_time()
    {
        await SaveAsync("Nas", rating: 9, owned: true);
        await SaveAsync("Nas", rating: 9, owned: false);
        await SaveAsync("Radiohead", rating: 4, owned: true);

        var stats = await StatsAsync();

        Assert.Equal(3, stats.GetProperty("reviews").GetInt32());
        Assert.Equal(7.3m, stats.GetProperty("averageRating").GetDecimal());
        Assert.Equal(2, stats.GetProperty("ownedPhysically").GetInt32());
        Assert.Equal(
            [(1, 0), (2, 0), (3, 0), (4, 1), (5, 0), (6, 0), (7, 0), (8, 0), (9, 2), (10, 0)],
            RatingsOf(stats));
    }

    // 8.25 is halfway, and reads as 8.3 rather than going to the even 8.2.
    [Fact]
    public async Task Round_a_halfway_average_up()
    {
        foreach (var rating in new[] { 8, 8, 8, 9 })
        {
            await SaveAsync("Nas", rating);
        }

        var stats = await StatsAsync();

        Assert.Equal(8.3m, stats.GetProperty("averageRating").GetDecimal());
        Assert.Equal([("Nas", 4, 8.3m)], RankingOf(stats, "artists", "mostReviewed"));
    }

    [Fact]
    public async Task Offer_only_years_with_a_review_newest_first_but_count_the_empty_ones_between()
    {
        await SaveAsync("Nas", reviewed: "2022-05-01");
        await SaveAsync("Nas", reviewed: "2025-05-01");
        await SaveAsync("Nas", reviewed: "2025-06-01");

        var stats = await StatsAsync();

        Assert.Equal([2025, 2022], stats.GetProperty("years").EnumerateArray().Select(year => year.GetInt32()));
        Assert.Equal([(2022, null, 1), (2023, null, 0), (2024, null, 0), (2025, null, 2)], PeriodsOf(stats));
    }

    [Fact]
    public async Task Count_a_year_from_its_first_day_to_its_last()
    {
        await SaveAsync("Before", rating: 1, reviewed: "2024-12-31");
        await SaveAsync("First day", rating: 6, reviewed: "2025-01-01");
        await SaveAsync("Last day", rating: 9, reviewed: "2025-12-31", owned: false);
        await SaveAsync("After", rating: 1, reviewed: "2026-01-01");

        var stats = await StatsAsync("2025");

        Assert.Equal(2025, stats.GetProperty("year").GetInt32());
        Assert.Equal(2, stats.GetProperty("reviews").GetInt32());
        Assert.Equal(7.5m, stats.GetProperty("averageRating").GetDecimal());
        Assert.Equal(1, stats.GetProperty("ownedPhysically").GetInt32());
        Assert.Equal(["Last day", "First day"], TopRatedArtistsOf(stats));
        Assert.Equal(
            Enumerable.Range(1, 12).Select(month => (2025, (int?)month, month is 1 or 12 ? 1 : 0)),
            PeriodsOf(stats));

        // What there is to pick from doesn't narrow with the year picked.
        Assert.Equal([2026, 2025, 2024], stats.GetProperty("years").EnumerateArray().Select(year => year.GetInt32()));
    }

    [Fact]
    public async Task Have_nothing_to_add_up_in_a_year_without_reviews()
    {
        await SaveAsync("Nas", reviewed: "2026-03-04");

        var stats = await StatsAsync("2020");

        Assert.Equal(0, stats.GetProperty("reviews").GetInt32());
        Assert.Equal(JsonValueKind.Null, stats.GetProperty("averageRating").ValueKind);
        Assert.Equal(12, PeriodsOf(stats).Length);
        Assert.Equal([2026], stats.GetProperty("years").EnumerateArray().Select(year => year.GetInt32()));
    }

    [Theory]
    [InlineData("26")]
    [InlineData("20265")]
    [InlineData("-202")]
    [InlineData("latest")]
    [InlineData("")]
    public async Task Refuse_a_year_that_is_not_four_digits(string year)
    {
        var response = await _client.GetAsync($"/api/stats?year={year}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("year", out _));
    }

    [Fact]
    public async Task Show_the_six_highest_rated_and_the_most_recent_of_equals_first()
    {
        await SaveAsync("Seventh", rating: 7, reviewed: "2026-06-01");
        await SaveAsync("Older nine", rating: 9, reviewed: "2026-01-01");
        await SaveAsync("Ten", rating: 10, reviewed: "2020-01-01");
        await SaveAsync("Newer nine", rating: 9, reviewed: "2026-02-01");
        await SaveAsync("Eight", rating: 8, reviewed: "2026-01-03");
        await SaveAsync("Older eight", rating: 8, reviewed: "2026-01-02");
        await SaveAsync("Oldest eight", rating: 8, reviewed: "2026-01-01");

        var stats = await StatsAsync();

        Assert.Equal(
            ["Ten", "Newer nine", "Older nine", "Eight", "Older eight", "Oldest eight"],
            TopRatedArtistsOf(stats));

        // Enough to draw a cover and open its Review.
        var top = stats.GetProperty("topRated")[0];
        var review = await _client.GetFromJsonAsync<JsonElement>($"/api/reviews/{top.GetProperty("id").GetGuid()}");
        Assert.Equal(10, top.GetProperty("rating").GetInt32());
        Assert.Equal(review.GetProperty("project").GetProperty("title").GetString(), top.GetProperty("title").GetString());
        Assert.Equal(
            review.GetProperty("project").GetProperty("coverArtUrl").GetString(),
            top.GetProperty("coverArtUrl").GetString());
    }

    [Fact]
    public async Task Rank_the_most_reviewed_with_ties_to_the_average_then_the_name()
    {
        await SaveManyAsync("Three", 5, 5, 5);
        await SaveManyAsync("Two low", 6, 6);
        await SaveManyAsync("bravo", 7, 9);
        await SaveManyAsync("Alpha", 8, 8);
        await SaveManyAsync("Charlie", 8, 8);

        var stats = await StatsAsync();

        // "bravo" sits between the others because case doesn't order names.
        Assert.Equal(
            [("Three", 3, 5m), ("Alpha", 2, 8m), ("bravo", 2, 8m), ("Charlie", 2, 8m), ("Two low", 2, 6m)],
            RankingOf(stats, "artists", "mostReviewed"));
    }

    [Fact]
    public async Task Rank_the_highest_average_with_ties_to_the_count_then_the_name()
    {
        await SaveManyAsync("Four", 8, 8, 8, 8);
        await SaveManyAsync("Bravo", 7, 8, 9);
        await SaveManyAsync("alpha", 8, 8, 8);
        await SaveManyAsync("Best", 9, 9, 10);

        var stats = await StatsAsync();

        Assert.Equal(
            [("Best", 3, 9.3m), ("Four", 4, 8m), ("alpha", 3, 8m), ("Bravo", 3, 8m)],
            RankingOf(stats, "artists", "highestAverage"));
    }

    // Both read 8.3, but 25 out of 3 is the higher, whatever has more Reviews.
    [Fact]
    public async Task Rank_by_the_average_itself_rather_than_the_rounded_one()
    {
        await SaveManyAsync("Four", 8, 8, 8, 9);
        await SaveManyAsync("Three", 8, 8, 9);

        var stats = await StatsAsync();

        Assert.Equal([("Three", 3, 8.3m), ("Four", 4, 8.3m)], RankingOf(stats, "artists", "highestAverage"));
    }

    [Fact]
    public async Task List_artists_from_two_reviews_and_average_them_from_three()
    {
        await SaveManyAsync("Once", 10);
        await SaveManyAsync("Twice", 9, 9);
        await SaveManyAsync("Thrice", 5, 5, 5);

        var artists = (await StatsAsync()).GetProperty("artists");

        Assert.Equal(2, artists.GetProperty("mostReviewed").GetProperty("minimum").GetInt32());
        Assert.Equal(["Thrice", "Twice"], NamesOf(artists.GetProperty("mostReviewed")));
        Assert.Equal(3, artists.GetProperty("highestAverage").GetProperty("minimum").GetInt32());
        Assert.Equal(["Thrice"], NamesOf(artists.GetProperty("highestAverage")));
    }

    [Fact]
    public async Task List_recommenders_from_one_review_and_average_them_from_three()
    {
        await SaveManyFromAsync("Once", 10);
        await SaveManyFromAsync("Twice", 9, 9);
        await SaveManyFromAsync("Thrice", 5, 5, 5);

        var recommenders = (await StatsAsync()).GetProperty("recommenders");

        Assert.Equal(1, recommenders.GetProperty("mostReviewed").GetProperty("minimum").GetInt32());
        Assert.Equal(["Thrice", "Twice", "Once"], NamesOf(recommenders.GetProperty("mostReviewed")));
        Assert.Equal(3, recommenders.GetProperty("highestAverage").GetProperty("minimum").GetInt32());
        Assert.Equal(["Thrice"], NamesOf(recommenders.GetProperty("highestAverage")));
    }

    // The year's own Reviews have to reach it: ones from other years don't help.
    [Fact]
    public async Task Average_from_two_reviews_within_a_year()
    {
        await SaveAsync("Twice", rating: 9, recommender: "Sam", reviewed: "2026-01-01");
        await SaveAsync("Twice", rating: 8, recommender: "Sam", reviewed: "2026-02-01");
        await SaveAsync("Once", rating: 10, recommender: "Jess", reviewed: "2026-03-01");
        await SaveAsync("Once", rating: 10, recommender: "Jess", reviewed: "2025-03-01");

        var stats = await StatsAsync("2026");

        foreach (var ranked in new[] { "artists", "recommenders" })
        {
            Assert.Equal(2, stats.GetProperty(ranked).GetProperty("highestAverage").GetProperty("minimum").GetInt32());
        }

        Assert.Equal([("Twice", 2, 8.5m)], RankingOf(stats, "artists", "mostReviewed"));
        Assert.Equal([("Twice", 2, 8.5m)], RankingOf(stats, "artists", "highestAverage"));
        Assert.Equal([("Sam", 2, 8.5m)], RankingOf(stats, "recommenders", "highestAverage"));
    }

    [Fact]
    public async Task Leave_reviews_with_no_recommender_out_and_count_them()
    {
        await SaveAsync("Nas", rating: 9, recommender: "Sam");
        await SaveAsync("Nas", rating: 1, recommender: "", reviewed: "2025-01-01");
        await SaveAsync("Nas", rating: 1, recommender: "");

        Assert.Equal([("Sam", 1, 9m)], RankingOf(await StatsAsync(), "recommenders", "mostReviewed"));
        Assert.Equal(2, (await StatsAsync()).GetProperty("withoutRecommender").GetInt32());
        Assert.Equal(1, (await StatsAsync("2026")).GetProperty("withoutRecommender").GetInt32());
    }

    [Fact]
    public async Task List_every_decade_newest_first_whatever_its_count()
    {
        await SaveAsync("A", rating: 6, released: "1990");
        await SaveAsync("B", rating: 9, released: "1999-12-31");
        await SaveAsync("C", rating: 10, released: "2000-01");
        await SaveAsync("D", rating: 7, released: "1959-08-17");

        var stats = await StatsAsync();

        Assert.Equal([(2000, 1, 10m), (1990, 2, 7.5m), (1950, 1, 7m)], DecadesOf(stats));
        Assert.Equal(0, stats.GetProperty("withoutReleaseDate").GetInt32());
    }

    // An empty date is stored as it came, and is no more in a decade than none.
    [Fact]
    public async Task Leave_reviews_with_no_release_date_out_of_the_decades_and_count_them()
    {
        await SaveAsync("A", rating: 6, released: "1994");
        await SaveAsync("B", rating: 1, released: null);
        await SaveAsync("C", rating: 1, released: "");
        await SaveAsync("D", rating: 1, released: null, reviewed: "2025-01-01");

        Assert.Equal([(1990, 1, 6m)], DecadesOf(await StatsAsync()));
        Assert.Equal(3, (await StatsAsync()).GetProperty("withoutReleaseDate").GetInt32());
        Assert.Equal(2, (await StatsAsync("2026")).GetProperty("withoutReleaseDate").GetInt32());
    }

    /// <summary>
    /// The page's promise: tapping a number opens a list of that many Reviews.
    /// Names differing only by case or a space are different names to both.
    /// </summary>
    [Fact]
    public async Task Count_as_the_reviews_list_filters()
    {
        await SaveAsync("Tyler, The Creator", rating: 9, recommender: "!!!", released: "2019-05-17", reviewed: "2024-02-29");
        await SaveAsync("Tyler, The Creator", rating: 9, recommender: "!!!", released: "2010", reviewed: "2024-02-01");
        await SaveAsync("tyler, the creator", rating: 8, recommender: "bob", released: "2020-01-01", reviewed: "2024-03-01");
        await SaveAsync("tyler, the creator", rating: 7, recommender: "Bob", released: null, reviewed: "2024-01-31");
        await SaveAsync("Tyler, The Creator", rating: 9, recommender: "Bob ", released: "2019", reviewed: "2023-12-31");

        var stats = await StatsAsync("2024");
        const string InTheYear = "&reviewed=2024-01-01..2024-12-31";

        await AssertListedAsync(stats.GetProperty("reviews").GetInt32(), InTheYear[1..]);

        foreach (var (rating, reviews) in RatingsOf(stats))
        {
            await AssertListedAsync(reviews, $"rating={rating}{InTheYear}");
        }

        foreach (var (year, month, reviews) in PeriodsOf(stats))
        {
            var last = DateTime.DaysInMonth(year, month!.Value);
            await AssertListedAsync(reviews, $"reviewed={year}-{month:00}-01..{year}-{month:00}-{last}");
        }

        foreach (var (name, reviews, _) in RankingOf(stats, "artists", "mostReviewed"))
        {
            await AssertListedAsync(reviews, $"artist={Escaped(name)}{InTheYear}");
        }

        foreach (var (name, reviews, _) in RankingOf(stats, "recommenders", "mostReviewed"))
        {
            await AssertListedAsync(reviews, $"recommender={Escaped(name)}{InTheYear}");
        }

        foreach (var (decade, reviews, _) in DecadesOf(stats))
        {
            await AssertListedAsync(reviews, $"released={decade}..{decade + 9}{InTheYear}");
        }

        Assert.Equal(2, RankingOf(stats, "artists", "mostReviewed").Length);
        Assert.Equal(3, RankingOf(stats, "recommenders", "mostReviewed").Length);
    }

    [Fact]
    public async Task Count_only_the_users_own_reviews()
    {
        using var someoneElse = _factory.CreateClientFor("user_test_someone_else");
        await SaveAsync("Nas", rating: 6, recommender: "Sam", released: "1994", reviewed: "2026-01-01");
        await SaveManyAsync(someoneElse, "Nas", "Their sister", "2019-01-01", 10, 10, 10);

        var mine = await StatsAsync();

        Assert.Equal(1, mine.GetProperty("reviews").GetInt32());
        Assert.Equal(6m, mine.GetProperty("averageRating").GetDecimal());
        Assert.Equal([2026], mine.GetProperty("years").EnumerateArray().Select(year => year.GetInt32()));
        Assert.Equal([(2026, null, 1)], PeriodsOf(mine));
        Assert.Single(mine.GetProperty("topRated").EnumerateArray());
        Assert.Empty(RankingOf(mine, "artists", "mostReviewed"));
        Assert.Equal([("Sam", 1, 6m)], RankingOf(mine, "recommenders", "mostReviewed"));

        var theirs = await someoneElse.GetFromJsonAsync<JsonElement>("/api/stats");
        Assert.Equal(3, theirs.GetProperty("reviews").GetInt32());
    }

    private async Task<JsonElement> StatsAsync(string? year = null) =>
        await _client.GetFromJsonAsync<JsonElement>(year is null ? "/api/stats" : $"/api/stats?year={year}");

    private async Task AssertListedAsync(int expected, string filters)
    {
        var page = await _client.GetFromJsonAsync<JsonElement>($"/api/reviews?page=1&size=25&{filters}");
        Assert.Equal(expected, page.GetProperty("total").GetInt32());
    }

    /// <summary>A name as the browser writes it in the list's URL.</summary>
    private static string Escaped(string name) =>
        Uri.EscapeDataString(name.Replace(",", "\\,").Replace("!", "\\!"));

    private Task SaveManyAsync(string artist, params int[] ratings) =>
        SaveManyAsync(_client, artist, "A friend", "2026-03-04", ratings);

    private Task SaveManyFromAsync(string recommender, params int[] ratings) =>
        SaveManyAsync(_client, "Nas", recommender, "2026-03-04", ratings);

    private static async Task SaveManyAsync(
        HttpClient client, string artist, string recommender, string reviewed, params int[] ratings)
    {
        foreach (var rating in ratings)
        {
            await SaveAsync(client, artist, rating, recommender, reviewed, "2020", owned: true);
        }
    }

    private Task SaveAsync(
        string artist,
        int rating = 8,
        string recommender = "A friend",
        string reviewed = "2026-03-04",
        string? released = "2020",
        bool owned = true) =>
        SaveAsync(_client, artist, rating, recommender, reviewed, released, owned);

    private static async Task SaveAsync(
        HttpClient client, string artist, int rating, string recommender, string reviewed, string? released, bool owned)
    {
        var candidate = new ProjectCandidate
        {
            MusicBrainzId = Guid.NewGuid(),
            Artist = artist,
            Title = $"{artist}, {rating}, {reviewed}",
            PrimaryType = "Album",
            FirstReleaseDate = released,
        };

        (await client.PostAsJsonAsync("/api/reviews", NewReview.Of(candidate, rating, recommender, reviewed, owned)))
            .EnsureSuccessStatusCode();
    }

    private static (int Rating, int Reviews)[] RatingsOf(JsonElement stats) =>
    [
        .. stats.GetProperty("ratings").EnumerateArray()
            .Select(one => (one.GetProperty("rating").GetInt32(), one.GetProperty("reviews").GetInt32())),
    ];

    private static (int Year, int? Month, int Reviews)[] PeriodsOf(JsonElement stats) =>
    [
        .. stats.GetProperty("periods").EnumerateArray()
            .Select(one => (
                one.GetProperty("year").GetInt32(),
                one.GetProperty("month").ValueKind == JsonValueKind.Null ? (int?)null : one.GetProperty("month").GetInt32(),
                one.GetProperty("reviews").GetInt32())),
    ];

    private static string[] TopRatedArtistsOf(JsonElement stats) =>
        [.. stats.GetProperty("topRated").EnumerateArray().Select(one => one.GetProperty("artist").GetString()!)];

    private static (string Name, int Reviews, decimal Average)[] RankingOf(JsonElement stats, string ranked, string by) =>
    [
        .. stats.GetProperty(ranked).GetProperty(by).GetProperty("standings").EnumerateArray()
            .Select(one => (
                one.GetProperty("name").GetString()!,
                one.GetProperty("reviews").GetInt32(),
                one.GetProperty("averageRating").GetDecimal())),
    ];

    private static string[] NamesOf(JsonElement ranking) =>
        [.. ranking.GetProperty("standings").EnumerateArray().Select(one => one.GetProperty("name").GetString()!)];

    private static (int Decade, int Reviews, decimal Average)[] DecadesOf(JsonElement stats) =>
    [
        .. stats.GetProperty("decades").EnumerateArray()
            .Select(one => (
                one.GetProperty("decade").GetInt32(),
                one.GetProperty("reviews").GetInt32(),
                one.GetProperty("averageRating").GetDecimal())),
    ];
}
