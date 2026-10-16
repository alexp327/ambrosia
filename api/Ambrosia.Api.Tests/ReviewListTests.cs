using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Data;
using Ambrosia.Api.Models;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class ReviewListTests(PostgresFixture postgres) : IDisposable
{
    private const string SomeoneElse = "7c9e4a11-0000-4000-8000-000000000abc";

    private readonly List<AmbrosiaApiFactory> _factories = [];

    [Fact]
    public async Task Return_nothing_from_an_unseeded_database()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/reviews?{ListPages.Whole}");

        response.EnsureSuccessStatusCode();
        Assert.Equal("""{"items":[],"total":0}""", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Return_every_review_with_its_project_embedded()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var reviews = await client.ListReviewsAsync();

        Assert.Equal(FixtureData.Projects.Count, reviews!.Length);

        var seeded = FixtureData.Projects[0];
        var project = reviews[0].GetProperty("project");
        Assert.Equal(seeded.Artist, project.GetProperty("artist").GetString());
        Assert.Equal(seeded.Title, project.GetProperty("title").GetString());
        Assert.Equal(seeded.FirstReleaseDate, project.GetProperty("firstReleaseDate").GetString());
        Assert.Equal(seeded.MusicBrainzId, project.GetProperty("musicBrainzId").GetGuid());
        Assert.Equal(9, reviews[0].GetProperty("rating").GetInt32());
    }

    [Fact]
    public async Task Return_the_most_recently_reviewed_first()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var reviews = await client.ListReviewsAsync();

        var dates = reviews!.Select(r => r.GetProperty("dateReviewed").GetString()).ToArray();
        Assert.Equal(dates.OrderByDescending(d => d).ToArray(), dates);
    }

    [Fact]
    public async Task Serialise_a_project_that_has_no_cover_art_without_error()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var reviews = await client.ListReviewsAsync();

        var withoutArt = reviews!.Single(r =>
            r.GetProperty("project").GetProperty("title").GetString() == FixtureData.Projects[2].Title);

        Assert.Equal(JsonValueKind.Null, withoutArt.GetProperty("project").GetProperty("coverArtUrl").ValueKind);
        Assert.Equal(JsonValueKind.Null, withoutArt.GetProperty("project").GetProperty("firstReleaseDate").ValueKind);
    }

    [Fact]
    public async Task Send_the_projects_type_as_the_single_word_a_reviewer_thinks_in()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var reviews = await client.ListReviewsAsync();

        var types = reviews!.ToDictionary(
            r => r.GetProperty("project").GetProperty("title").GetString()!,
            r => r.GetProperty("project").GetProperty("type").GetString());

        // The stored classifications are MusicBrainz's own; these are the words
        // the reviewer reads.
        Assert.Equal("Album", types[FixtureData.Projects[0].Title]);
        Assert.Equal("Mixtape", types[FixtureData.Projects[1].Title]);
        Assert.Equal("EP", types[FixtureData.Projects[2].Title]);
    }

    [Fact]
    public async Task Return_nothing_that_belongs_to_a_different_user()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);

        await using var factory = new AmbrosiaApiFactory(
            connectionString, "7c9e4a11-0000-4000-8000-000000000abc");
        using var client = factory.CreateClient();

        var reviews = await client.ListReviewsAsync();

        Assert.Empty(reviews!);
    }

    // Thirty Reviews on one day, so only the final tiebreak orders them: a
    // page boundary that fell inside a tie could repeat or skip a row.
    [Fact]
    public async Task Page_through_the_list_showing_every_review_exactly_once()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await SaveMany(client, 30);

        var first = await PageOf(client, "page=1&size=25");
        var second = await PageOf(client, "page=2&size=25");
        var whole = await PageOf(client, "page=1&size=100");

        Assert.Equal(25, first.Items.Length);
        Assert.Equal(5, second.Items.Length);
        Assert.Equal(30, first.Total);
        Assert.Equal(30, second.Total);
        Assert.Equal(TitlesOf(whole.Items), TitlesOf(first.Items).Concat(TitlesOf(second.Items)));
        Assert.Equal(30, TitlesOf(whole.Items).Distinct().Count());
    }

    [Fact]
    public async Task Count_every_match_of_the_filters_whatever_page_is_asked_for()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await SaveMany(client, 30);

        // Ratings run 1 to 10 three times over, so 1..9 is 27 of the 30.
        var page = await PageOf(client, "page=2&size=25&rating=1..9");

        Assert.Equal(27, page.Total);
        Assert.Equal(2, page.Items.Length);
    }

    [Fact]
    public async Task Return_no_rows_but_the_real_total_for_a_page_past_the_end()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var page = await PageOf(client, "page=4&size=25");

        Assert.Empty(page.Items);
        Assert.Equal(FixtureData.Projects.Count, page.Total);
    }

    [Theory]
    [InlineData("size=100", "page")]
    [InlineData("page=1", "size")]
    [InlineData("", "page")]
    [InlineData("", "size")]
    [InlineData("page=&size=100", "page")]
    [InlineData("page=one&size=100", "page")]
    [InlineData("page=0&size=100", "page")]
    [InlineData("page=-1&size=100", "page")]
    [InlineData("page=1.5&size=100", "page")]
    [InlineData("page=99999999&size=100", "page")]
    [InlineData("page=1&page=2&size=100", "page")]
    [InlineData("page=1&size=50", "size")]
    [InlineData("page=1&size=0", "size")]
    [InlineData("page=1&size=all", "size")]
    [InlineData("page=1&size=25&size=100", "size")]
    public async Task Refuse_a_missing_or_invalid_page_or_size(string query, string parameter)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var response = await client.GetAsync($"/api/reviews?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(parameter, out _));
    }

    // The fixture Reviews are rated 9 (Illmatic), 6 (Acid Rap) and 4 (My Iron
    // Lung), most recently reviewed first.
    [Theory]
    [InlineData("rating=9", new[] { "Illmatic" })]
    [InlineData("rating=9,4", new[] { "Illmatic", "My Iron Lung" })]
    [InlineData("rating=!9,4", new[] { "Acid Rap" })]
    [InlineData("rating=6..", new[] { "Illmatic", "Acid Rap" })]
    [InlineData("rating=..6", new[] { "Acid Rap", "My Iron Lung" })]
    [InlineData("rating=5..9", new[] { "Illmatic", "Acid Rap" })]
    [InlineData("rating=!5..9", new[] { "My Iron Lung" })]
    [InlineData("rating=!6..", new[] { "My Iron Lung" })]
    [InlineData("rating=!..6", new[] { "Illmatic" })]
    [InlineData("rating=1,2,3", new string[0])]
    public async Task Narrow_the_list_by_rating(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    [Theory]
    [InlineData("genre=rap")]
    [InlineData("rating=")]
    [InlineData("rating=nine")]
    [InlineData("rating=9,")]
    [InlineData("rating=!")]
    [InlineData("rating=..")]
    [InlineData("rating=9..6")]
    [InlineData("rating=1..2..3")]
    [InlineData("rating=11")]
    [InlineData("rating=0..5")]
    [InlineData("rating=9&rating=6")]
    public async Task Reject_a_parameter_it_does_not_understand(string query)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var response = await client.GetAsync($"/api/reviews?{ListPages.Whole}&{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.TryGetProperty("errors", out _));
    }

    // With Dummy rated 6 and reviewed after the fixtures, Acid Rap and Dummy tie
    // on rating, and the more recently reviewed of the two comes first either way.
    [Theory]
    [InlineData("", new[] { "Dummy", "Illmatic", "Acid Rap", "My Iron Lung" })]
    [InlineData("sort=-reviewed", new[] { "Dummy", "Illmatic", "Acid Rap", "My Iron Lung" })]
    [InlineData("sort=reviewed", new[] { "My Iron Lung", "Acid Rap", "Illmatic", "Dummy" })]
    [InlineData("sort=-rating", new[] { "Illmatic", "Dummy", "Acid Rap", "My Iron Lung" })]
    [InlineData("sort=rating", new[] { "My Iron Lung", "Dummy", "Acid Rap", "Illmatic" })]
    [InlineData("sort=rating&rating=..6", new[] { "My Iron Lung", "Dummy", "Acid Rap" })]
    public async Task Sort_the_list_by_one_key_in_either_direction(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        (await client.PostAsJsonAsync("/api/reviews", NewReview.Of(FakeCatalog.Unreviewed, rating: 6)))
            .EnsureSuccessStatusCode();

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    [Theory]
    [InlineData("sort=genre")]
    [InlineData("sort=")]
    [InlineData("sort=-")]
    [InlineData("sort=Rating")]
    [InlineData("sort=--rating")]
    [InlineData("sort=rating&sort=-reviewed")]
    public async Task Reject_a_sort_it_does_not_understand(string query)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var response = await client.GetAsync($"/api/reviews?{ListPages.Whole}&{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("sort", out _));
    }

    [Fact]
    public async Task Narrow_only_within_the_users_own_reviews()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var someoneElse = Client(connectionString, SomeoneElse);
        (await someoneElse.PostAsJsonAsync("/api/reviews", NewReview.Of(FakeCatalog.Unreviewed, rating: 9)))
            .EnsureSuccessStatusCode();

        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        var reviews = await client.ListReviewsAsync("rating=9");

        Assert.Equal(["Illmatic"], TitlesOf(reviews!));
    }

    // The fixture artists are Nas (Illmatic), Chance the Rapper (Acid Rap) and
    // Radiohead (My Iron Lung).
    [Theory]
    [InlineData("artist=Nas", new[] { "Illmatic" })]
    [InlineData("artist=Nas,Radiohead", new[] { "Illmatic", "My Iron Lung" })]
    [InlineData("artist=!Nas,Radiohead", new[] { "Acid Rap" })]
    [InlineData("artist=nas", new string[0])]
    [InlineData("artist=Chance", new string[0])]
    [InlineData("artist=Nas&rating=..6", new string[0])]
    [InlineData("artist=Nas,Radiohead&rating=..6", new[] { "My Iron Lung" })]
    public async Task Narrow_the_list_by_the_exact_credited_artist(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    // A comma inside a name, and a "!" opening one, are escaped with a
    // backslash (%5C) so they read as part of the name.
    [Theory]
    [InlineData("artist=Jay-Z", new[] { "The Blueprint" })]
    [InlineData("artist=Tyler%5C, The Creator", new[] { "IGOR" })]
    [InlineData("artist=Tyler", new string[0])]
    [InlineData("artist=%5C!!!", new[] { "Myth Takes" })]
    [InlineData("artist=Jay-Z,Tyler%5C, The Creator", new[] { "IGOR", "The Blueprint" })]
    [InlineData("artist=!Jay-Z,%5C!!!", new[] { "IGOR", "Watch the Throne" })]
    public async Task Match_a_collaboration_or_a_name_with_punctuation_only_as_credited(
        string query,
        string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await Save(client, Candidate("Jay-Z & Kanye West", "Watch the Throne"), dateReviewed: "2026-03-01");
        await Save(client, Candidate("Jay-Z", "The Blueprint"), dateReviewed: "2026-03-02");
        await Save(client, Candidate("Tyler, The Creator", "IGOR"), dateReviewed: "2026-03-03");
        await Save(client, Candidate("!!!", "Myth Takes"), dateReviewed: "2026-03-04");

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    // The fixture recommenders are "new release" (Illmatic), "A friend" (Acid
    // Rap) and none (My Iron Lung). An empty item is "none".
    [Theory]
    [InlineData("recommender=A friend", new[] { "Acid Rap" })]
    [InlineData("recommender=a friend", new string[0])]
    [InlineData("recommender=", new[] { "My Iron Lung" })]
    [InlineData("recommender=A friend,", new[] { "Acid Rap", "My Iron Lung" })]
    [InlineData("recommender=A friend,new release", new[] { "Illmatic", "Acid Rap" })]
    [InlineData("recommender=!A friend", new[] { "Illmatic", "My Iron Lung" })]
    [InlineData("recommender=!A friend,", new[] { "Illmatic" })]
    [InlineData("recommender=!", new[] { "Illmatic", "Acid Rap" })]
    [InlineData("recommender=!&rating=..6", new[] { "Acid Rap" })]
    public async Task Narrow_the_list_by_recommender_as_typed(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    // Part of an artist, a title or a Recommender, ignoring case, and across
    // them, as the Backlog's search does. The fixtures are Nas's Illmatic
    // ("new release"), Chance the Rapper's Acid Rap ("A friend") and
    // Radiohead's My Iron Lung (none).
    [Theory]
    [InlineData("q=nas", new[] { "Illmatic" })]
    [InlineData("q=IRON", new[] { "My Iron Lung" })]
    [InlineData("q=Friend", new[] { "Acid Rap" })]
    [InlineData("q=release", new[] { "Illmatic" })]
    [InlineData("q=nas%20illmatic", new[] { "Illmatic" })]
    [InlineData("q=%20lung%20", new[] { "My Iron Lung" })]
    [InlineData("q=a", new[] { "Illmatic", "Acid Rap", "My Iron Lung" })]
    [InlineData("q=a&rating=..6", new[] { "Acid Rap", "My Iron Lung" })]
    [InlineData("q=a&artist=Radiohead", new[] { "My Iron Lung" })]
    [InlineData("q=a&sort=reviewed", new[] { "My Iron Lung", "Acid Rap", "Illmatic" })]
    [InlineData("q=50%25", new string[0])]
    public async Task Search_the_list(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    [Theory]
    [InlineData("q=", "q")]
    [InlineData("q=%20", "q")]
    [InlineData("q=nas&q=iron", "q")]
    [InlineData("artist=", "artist")]
    [InlineData("artist=Nas,", "artist")]
    [InlineData("artist=!", "artist")]
    [InlineData("artist=Nas%5C", "artist")]
    [InlineData("artist=N%5Cas", "artist")]
    [InlineData("artist=Nas&artist=Radiohead", "artist")]
    [InlineData("recommender=Mom%5C", "recommender")]
    [InlineData("recommender=Mom&recommender=Dad", "recommender")]
    public async Task Reject_a_text_filter_it_cannot_read(string query, string parameter)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var response = await client.GetAsync($"/api/reviews?{ListPages.Whole}&{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(parameter, out _));
    }

    // Lower-case "dvsn" sorts among the Ds, "The Beatles" among the Ts. Within
    // one artist, oldest release first whichever way the artists run. "Bob" and
    // "bob" are one place in the order, so the more recently reviewed comes first.
    [Theory]
    [InlineData("sort=artist", new[] { "Xen", "Sept. 5th", "Morning After", "Carrie & Lowell", "Abbey Road" })]
    [InlineData("sort=-artist", new[] { "Abbey Road", "Carrie & Lowell", "Sept. 5th", "Morning After", "Xen" })]
    [InlineData("sort=recommender", new[] { "Abbey Road", "Carrie & Lowell", "Xen", "Morning After", "Sept. 5th" })]
    [InlineData("sort=-recommender", new[] { "Morning After", "Sept. 5th", "Carrie & Lowell", "Xen", "Abbey Road" })]
    public async Task Sort_text_without_regard_to_case_keeping_a_leading_the(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await Save(client, Candidate("dvsn", "Sept. 5th", "2016-04-01"), "Zoe", "2026-03-01");
        await Save(client, Candidate("The Beatles", "Abbey Road", "1969-09-26"), "", "2026-03-02");
        await Save(client, Candidate("Arca", "Xen", "2014-11-03"), "Bob", "2026-03-03");
        await Save(client, Candidate("Sufjan Stevens", "Carrie & Lowell", "2015"), "bob", "2026-03-04");
        await Save(client, Candidate("dvsn", "Morning After", "2016-10-28"), "zoe", "2026-03-05");

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    // A Project with no release date is the oldest of its artist's.
    [Fact]
    public async Task Put_an_undated_project_first_among_its_artists()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await Save(client, Candidate("Radiohead", "OK Computer", "1997-05-21"), dateReviewed: "2026-03-01");
        await Save(client, Candidate("Radiohead", "My Iron Lung", null), dateReviewed: "2026-03-02");
        await Save(client, Candidate("Radiohead", "Pablo Honey", "1993"), dateReviewed: "2026-03-03");

        var reviews = await client.ListReviewsAsync("sort=-artist");

        Assert.Equal(["My Iron Lung", "Pablo Honey", "OK Computer"], TitlesOf(reviews!));
    }

    // Six Projects whose display types are, newest reviewed first: Single,
    // EP, none, Mixtape (an EP classified mixtape, in lower case), Mixtape (an
    // album classified mixtape) and Album. A Project with no type is kept by
    // "is not", since nothing listed is its type.
    [Theory]
    [InlineData("type=Album", new[] { "The Blueprint" })]
    [InlineData("type=Mixtape", new[] { "Lil Nas EP", "Coloring Book" })]
    [InlineData("type=Album,EP", new[] { "Kid A Mnesia EP", "The Blueprint" })]
    [InlineData("type=!Album", new[] { "Old Town Road", "Kid A Mnesia EP", "Untitled", "Lil Nas EP", "Coloring Book" })]
    [InlineData("type=!Mixtape,Single", new[] { "Kid A Mnesia EP", "Untitled", "The Blueprint" })]
    [InlineData("type=album", new string[0])]
    [InlineData("type=Mixtape/Street", new string[0])]
    [InlineData("type=Mixtape&rating=..6", new string[0])]
    [InlineData("sort=type", new[] { "Untitled", "The Blueprint", "Kid A Mnesia EP", "Lil Nas EP", "Coloring Book", "Old Town Road" })]
    [InlineData("sort=-type", new[] { "Old Town Road", "Lil Nas EP", "Coloring Book", "Kid A Mnesia EP", "The Blueprint", "Untitled" })]
    [InlineData("sort=-type&type=!Single", new[] { "Lil Nas EP", "Coloring Book", "Kid A Mnesia EP", "The Blueprint", "Untitled" })]
    public async Task Narrow_and_sort_the_list_by_the_type_a_reviewer_sees(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await SaveTyped(client);

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    // Whatever type a row shows, filtering by that type finds exactly the rows
    // that show it, and sorting by type groups them in that order.
    [Fact]
    public async Task Filter_and_sort_by_type_agree_with_the_type_each_review_shows()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await SaveTyped(client);

        var all = await client.ListReviewsAsync();
        var shown = all!.GroupBy(TypeOf).ToArray();

        foreach (var group in shown.Where(group => group.Key is not null))
        {
            var matching = await client.ListReviewsAsync($"type={group.Key}");
            Assert.Equal(TitlesOf([.. group]), TitlesOf(matching!));
        }

        var sorted = await client.ListReviewsAsync("sort=type");
        Assert.Equal(
            shown.Select(group => group.Key).OrderBy(type => type?.ToLowerInvariant(), StringComparer.Ordinal),
            sorted!.Select(TypeOf).Distinct());
    }

    [Theory]
    [InlineData("type=")]
    [InlineData("type=!")]
    [InlineData("type=Album,")]
    [InlineData("type=Album%5C")]
    [InlineData("type=Album&type=EP")]
    public async Task Reject_a_type_filter_it_cannot_read(string query)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var response = await client.GetAsync($"/api/reviews?{ListPages.Whole}&{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("type", out _));
    }

    // Five Projects, newest reviewed first: My Iron Lung (no release date),
    // good kid (2012), Madvillainy (2004), The Infamous (1995) and Illmatic
    // (1994). A title is matched as part of it, ignoring case.
    [Theory]
    [InlineData("title=ill", new[] { "Madvillainy", "Illmatic" })]
    [InlineData("title=ILL", new[] { "Madvillainy", "Illmatic" })]
    [InlineData("title=!ill", new[] { "My Iron Lung", "good kid, m.A.A.d city", "The Infamous" })]
    [InlineData("title=the", new[] { "The Infamous" })]
    [InlineData("title=kid%5C, m", new[] { "good kid, m.A.A.d city" })]
    [InlineData("title=%25", new string[0])]
    [InlineData("title=_", new string[0])]
    [InlineData("title=ill&rating=..6", new string[0])]
    public async Task Narrow_the_list_by_part_of_the_title(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await SaveDated(client);

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    // The year is the first release date's, however precise the date; a
    // Project with none has no year to be in range.
    [Theory]
    [InlineData("released=1995..", new[] { "good kid, m.A.A.d city", "Madvillainy", "The Infamous" })]
    [InlineData("released=..1995", new[] { "The Infamous", "Illmatic" })]
    [InlineData("released=1994..1995", new[] { "The Infamous", "Illmatic" })]
    [InlineData("released=2004..2004", new[] { "Madvillainy" })]
    [InlineData("released=1996..2003", new string[0])]
    public async Task Narrow_the_list_by_release_year(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await SaveDated(client);

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    // Both ends are whole days, and both are in range.
    [Theory]
    [InlineData("reviewed=2026-02-01..", new[] { "My Iron Lung", "good kid, m.A.A.d city", "Madvillainy", "The Infamous" })]
    [InlineData("reviewed=..2026-02-28", new[] { "Madvillainy", "The Infamous", "Illmatic" })]
    [InlineData("reviewed=2026-02-01..2026-02-28", new[] { "Madvillainy", "The Infamous" })]
    [InlineData("reviewed=2026-03-15..2026-03-15", new[] { "good kid, m.A.A.d city" })]
    [InlineData("reviewed=2026-02-01..&released=..2000", new[] { "The Infamous" })]
    public async Task Narrow_the_list_by_date_reviewed(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await SaveDated(client);

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    // Lower-case "good kid" sorts among the Gs, and "The Infamous" among the
    // Ts. No release date is the lowest; a year alone sorts before any date
    // within it.
    [Theory]
    [InlineData("sort=title", new[] { "good kid, m.A.A.d city", "Illmatic", "Madvillainy", "My Iron Lung", "The Infamous" })]
    [InlineData("sort=-title", new[] { "The Infamous", "My Iron Lung", "Madvillainy", "Illmatic", "good kid, m.A.A.d city" })]
    [InlineData("sort=released", new[] { "My Iron Lung", "Illmatic", "The Infamous", "Madvillainy", "good kid, m.A.A.d city" })]
    [InlineData("sort=-released", new[] { "good kid, m.A.A.d city", "Madvillainy", "The Infamous", "Illmatic", "My Iron Lung" })]
    public async Task Sort_by_title_or_release_date(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await SaveDated(client);

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    // Two Projects released the same day, and two with no date, tie; the more
    // recently reviewed of each pair comes first, whichever way the dates run.
    [Theory]
    [InlineData("sort=released", new[] { "Untitled", "Unknown", "Earlier", "Later" })]
    [InlineData("sort=-released", new[] { "Earlier", "Later", "Untitled", "Unknown" })]
    public async Task Break_a_release_date_tie_by_date_reviewed(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await Save(client, Candidate("Various", "Later", "2001-01-01"), dateReviewed: "2026-03-01");
        await Save(client, Candidate("Various", "Earlier", "2001-01-01"), dateReviewed: "2026-03-02");
        await Save(client, Candidate("Various", "Unknown", null), dateReviewed: "2026-03-03");
        await Save(client, Candidate("Various", "Untitled", null), dateReviewed: "2026-03-04");

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    // Newest reviewed first: My Iron Lung (recommended 20 February 2026),
    // Madvillainy (1 November 2025), The Infamous (no day) and Illmatic
    // (25 December 2025). Named as on the Backlog. ADR-0013.
    [Theory]
    [InlineData("recommended=2025-12-25..", new[] { "My Iron Lung", "Illmatic" })]
    [InlineData("recommended=..2025-12-25", new[] { "Madvillainy", "Illmatic" })]
    [InlineData("recommended=2025-11-01..2025-11-01", new[] { "Madvillainy" })]
    [InlineData("sort=recommended", new[] { "The Infamous", "Madvillainy", "Illmatic", "My Iron Lung" })]
    [InlineData("sort=-recommended", new[] { "My Iron Lung", "Illmatic", "Madvillainy", "The Infamous" })]
    [InlineData("sort=-recommended&recommended=..2025-12-31", new[] { "Illmatic", "Madvillainy" })]
    public async Task Narrow_and_sort_the_list_by_date_recommended(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await SaveRecommended(client);

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    [Theory]
    [InlineData("recommended=2026", "recommended")]
    [InlineData("recommended=2025-02-30..", "recommended")]
    [InlineData("title=", "title")]
    [InlineData("title=!", "title")]
    [InlineData("title=kid, m", "title")]
    [InlineData("title=ill%5C", "title")]
    [InlineData("title=ill&title=kid", "title")]
    [InlineData("released=1995", "released")]
    [InlineData("released=..", "released")]
    [InlineData("released=95..", "released")]
    [InlineData("released=1999..1990", "released")]
    [InlineData("released=!1990..", "released")]
    [InlineData("released=1990-01-01..", "released")]
    [InlineData("released=1990..1995..2000", "released")]
    [InlineData("reviewed=2026-01-01", "reviewed")]
    [InlineData("reviewed=..", "reviewed")]
    [InlineData("reviewed=2026-13-01..", "reviewed")]
    [InlineData("reviewed=..2026-1-1", "reviewed")]
    [InlineData("reviewed=2026-03-01..2026-02-01", "reviewed")]
    [InlineData("reviewed=!2026-01-01..", "reviewed")]
    [InlineData("reviewed=2026..", "reviewed")]
    public async Task Reject_a_title_or_date_filter_it_cannot_read(string query, string parameter)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var response = await client.GetAsync($"/api/reviews?{ListPages.Whole}&{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(parameter, out _));
    }

    // Newest reviewed first: Dummy (neither), My Iron Lung (both), Acid Rap
    // (in the Backlog only) and Illmatic (owned only). Someone else has Dummy
    // in their Backlog, which is not this reviewer's.
    [Theory]
    [InlineData("ownedPhysically=yes", new[] { "My Iron Lung", "Illmatic" })]
    [InlineData("ownedPhysically=no", new[] { "Dummy", "Acid Rap" })]
    [InlineData("inBacklog=yes", new[] { "My Iron Lung", "Acid Rap" })]
    [InlineData("inBacklog=no", new[] { "Dummy", "Illmatic" })]
    [InlineData("ownedPhysically=yes&inBacklog=no", new[] { "Illmatic" })]
    [InlineData("ownedPhysically=no&inBacklog=no", new[] { "Dummy" })]
    [InlineData("inBacklog=yes&title=acid", new[] { "Acid Rap" })]
    public async Task Narrow_the_list_by_owned_physically_or_being_in_the_backlog(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await SaveFlagged(client, Client(connectionString, SomeoneElse));

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    // Yes is higher than no, and each half is newest reviewed first whichever
    // way the flag runs.
    [Theory]
    [InlineData("sort=-ownedPhysically", new[] { "My Iron Lung", "Illmatic", "Dummy", "Acid Rap" })]
    [InlineData("sort=ownedPhysically", new[] { "Dummy", "Acid Rap", "My Iron Lung", "Illmatic" })]
    [InlineData("sort=-inBacklog", new[] { "My Iron Lung", "Acid Rap", "Dummy", "Illmatic" })]
    [InlineData("sort=inBacklog", new[] { "Dummy", "Illmatic", "My Iron Lung", "Acid Rap" })]
    [InlineData("sort=-inBacklog&ownedPhysically=yes", new[] { "My Iron Lung", "Illmatic" })]
    public async Task Sort_by_owned_physically_or_being_in_the_backlog(string query, string[] titles)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await SaveFlagged(client, Client(connectionString, SomeoneElse));

        var reviews = await client.ListReviewsAsync(query);

        Assert.Equal(titles, TitlesOf(reviews!));
    }

    [Fact]
    public async Task Say_which_reviews_are_of_projects_in_the_backlog()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await SaveFlagged(client, Client(connectionString, SomeoneElse));

        var reviews = await client.ListReviewsAsync();

        Assert.Equal(
            [false, true, true, false],
            reviews!.Select(r => r.GetProperty("inBacklog").GetBoolean()));
    }

    [Theory]
    [InlineData("ownedPhysically=", "ownedPhysically")]
    [InlineData("ownedPhysically=true", "ownedPhysically")]
    [InlineData("ownedPhysically=Yes", "ownedPhysically")]
    [InlineData("ownedPhysically=!yes", "ownedPhysically")]
    [InlineData("ownedPhysically=yes,no", "ownedPhysically")]
    [InlineData("ownedPhysically=yes&ownedPhysically=no", "ownedPhysically")]
    [InlineData("inBacklog=1", "inBacklog")]
    [InlineData("inBacklog=", "inBacklog")]
    [InlineData("redux=yes", "redux")]
    [InlineData("sort=redux", "sort")]
    [InlineData("owned=yes", "owned")]
    [InlineData("sort=owned", "sort")]
    public async Task Reject_a_yes_or_no_filter_it_cannot_read(string query, string parameter)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var response = await client.GetAsync($"/api/reviews?{ListPages.Whole}&{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(parameter, out _));
    }

    private static async Task SaveDated(HttpClient client)
    {
        await Save(client, Candidate("Nas", "Illmatic", "1994-04-19"), dateReviewed: "2026-01-10");
        await Save(client, Candidate("Mobb Deep", "The Infamous", "1995"), dateReviewed: "2026-02-01");
        await Save(client, Candidate("Madvillain", "Madvillainy", "2004-03-23"), dateReviewed: "2026-02-28");
        await Save(client, Candidate("Kendrick Lamar", "good kid, m.A.A.d city", "2012-10"), dateReviewed: "2026-03-15");
        await Save(client, Candidate("Radiohead", "My Iron Lung", null), dateReviewed: "2026-04-01");
    }

    private static async Task SaveRecommended(HttpClient client)
    {
        await Save(client, Candidate("Nas", "Illmatic"), dateReviewed: "2026-01-10", dateRecommended: "2025-12-25");
        await Save(client, Candidate("Mobb Deep", "The Infamous"), dateReviewed: "2026-02-01");
        await Save(client, Candidate("Madvillain", "Madvillainy"), dateReviewed: "2026-02-28", dateRecommended: "2025-11-01");
        await Save(client, Candidate("Radiohead", "My Iron Lung"), dateReviewed: "2026-04-01", dateRecommended: "2026-02-20");
    }

    private static async Task SaveFlagged(HttpClient client, HttpClient someoneElse)
    {
        var acidRap = Candidate("Chance the Rapper", "Acid Rap");
        var myIronLung = Candidate("Radiohead", "My Iron Lung");
        var dummy = Candidate("Portishead", "Dummy");

        await Save(client, Candidate("Nas", "Illmatic"), dateReviewed: "2026-03-01", ownedPhysically: true);
        await Save(client, acidRap, dateReviewed: "2026-03-02", ownedPhysically: false);
        await Save(client, myIronLung, dateReviewed: "2026-03-03", ownedPhysically: true);
        await Save(client, dummy, dateReviewed: "2026-03-04", ownedPhysically: false);

        await Backlog(client, acidRap);
        await Backlog(client, myIronLung);
        await Backlog(someoneElse, dummy);
    }

    private static async Task Backlog(HttpClient client, ProjectCandidate candidate) =>
        (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(candidate))).EnsureSuccessStatusCode();

    private static async Task SaveTyped(HttpClient client)
    {
        await Save(client, Typed("The Blueprint", "Album", []), dateReviewed: "2026-03-01");
        await Save(client, Typed("Coloring Book", "Album", ["Mixtape/Street"]), dateReviewed: "2026-03-02");
        await Save(client, Typed("Lil Nas EP", "EP", ["Live", "mixtape/street"]), dateReviewed: "2026-03-03");
        await Save(client, Typed("Untitled", null, []), dateReviewed: "2026-03-04");
        await Save(client, Typed("Kid A Mnesia EP", "EP", []), dateReviewed: "2026-03-05");
        await Save(client, Typed("Old Town Road", "Single", ["Live"]), dateReviewed: "2026-03-06");
    }

    private static ProjectCandidate Typed(string title, string? primaryType, string[] secondaryTypes) =>
        Candidate("Various", title) with { PrimaryType = primaryType, SecondaryTypes = secondaryTypes };

    private static string? TypeOf(JsonElement review) =>
        review.GetProperty("project").GetProperty("type").GetString();

    private static ProjectCandidate Candidate(string artist, string title, string? firstReleaseDate = "2020") => new()
    {
        MusicBrainzId = Guid.NewGuid(),
        Artist = artist,
        Title = title,
        PrimaryType = "Album",
        FirstReleaseDate = firstReleaseDate,
    };

    private static async Task Save(
        HttpClient client,
        ProjectCandidate candidate,
        string recommender = "A friend",
        string dateReviewed = "2026-03-04",
        bool ownedPhysically = true,
        string? dateRecommended = null) =>
        (await client.PostAsJsonAsync(
            "/api/reviews",
            NewReview.Of(
                candidate,
                recommender: recommender,
                dateReviewed: dateReviewed,
                ownedPhysically: ownedPhysically,
                dateRecommended: dateRecommended)))
        .EnsureSuccessStatusCode();

    private static async Task SaveMany(HttpClient client, int count)
    {
        for (var i = 0; i < count; i++)
        {
            (await client.PostAsJsonAsync(
                    "/api/reviews",
                    NewReview.Of(Candidate("Various", $"Tape {i:00}"), rating: i % 10 + 1, dateReviewed: "2026-03-04")))
                .EnsureSuccessStatusCode();
        }
    }

    private static async Task<(JsonElement[] Items, int Total)> PageOf(HttpClient client, string query)
    {
        var page = await client.GetFromJsonAsync<JsonElement>($"/api/reviews?{query}");

        return ([.. page.GetProperty("items").EnumerateArray()], page.GetProperty("total").GetInt32());
    }

    private static string[] TitlesOf(JsonElement[] reviews) =>
        [.. reviews.Select(r => r.GetProperty("project").GetProperty("title").GetString()!)];

    private HttpClient Client(string connectionString, string userId)
    {
        var factory = new AmbrosiaApiFactory(connectionString, userId);
        _factories.Add(factory);
        return factory.CreateClient();
    }

    public void Dispose()
    {
        foreach (var factory in _factories)
        {
            factory.Dispose();
        }
    }
}
