using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Data;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class ReviewListTests(PostgresFixture postgres)
{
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
}
