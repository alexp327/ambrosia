using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Data;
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

        var response = await client.GetAsync("/api/reviews");

        response.EnsureSuccessStatusCode();
        Assert.Equal("[]", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Return_every_review_with_its_project_embedded()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var reviews = await client.GetFromJsonAsync<JsonElement[]>("/api/reviews");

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

        var reviews = await client.GetFromJsonAsync<JsonElement[]>("/api/reviews");

        var dates = reviews!.Select(r => r.GetProperty("dateReviewed").GetString()).ToArray();
        Assert.Equal(dates.OrderByDescending(d => d).ToArray(), dates);
    }

    [Fact]
    public async Task Serialise_a_project_that_has_no_cover_art_without_error()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var reviews = await client.GetFromJsonAsync<JsonElement[]>("/api/reviews");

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

        var reviews = await client.GetFromJsonAsync<JsonElement[]>("/api/reviews");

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

        var reviews = await client.GetFromJsonAsync<JsonElement[]>("/api/reviews");

        Assert.Empty(reviews!);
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

        var reviews = await client.GetFromJsonAsync<JsonElement[]>($"/api/reviews?{query}");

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

        var response = await client.GetAsync($"/api/reviews?{query}");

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

        var reviews = await client.GetFromJsonAsync<JsonElement[]>($"/api/reviews?{query}");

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

        var response = await client.GetAsync($"/api/reviews?{query}");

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
        var reviews = await client.GetFromJsonAsync<JsonElement[]>("/api/reviews?rating=9");

        Assert.Equal(["Illmatic"], TitlesOf(reviews!));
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
