using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Data;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class ReviewDetailTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Return_every_recorded_field_with_the_project_embedded()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        var seeded = FixtureData.ReviewsFor(Guid.Parse(AmbrosiaApiFactory.DefaultUserId))[0];

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var review = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{seeded.Id}");

        Assert.Equal(seeded.Rating, review.GetProperty("rating").GetInt32());
        Assert.Equal(seeded.Notes, review.GetProperty("notes").GetString());
        Assert.Equal(seeded.Highlights, review.GetProperty("highlights").GetString());
        Assert.Equal(seeded.Recommender, review.GetProperty("recommender").GetString());
        Assert.Equal(seeded.DateReviewed.ToString("yyyy-MM-dd"), review.GetProperty("dateReviewed").GetString());
        Assert.Equal(seeded.OwnedPhysically, review.GetProperty("ownedPhysically").GetBoolean());
        Assert.False(review.GetProperty("inBacklog").GetBoolean());
        Assert.False(review.TryGetProperty("needsReduxReview", out _));
        Assert.Equal(
            FixtureData.Projects[0].Title,
            review.GetProperty("project").GetProperty("title").GetString());
    }

    /// <summary>
    /// Marking for redux is adding the Project to the Backlog, and the Review
    /// says so for as long as it stays there. ADR-0012.
    /// </summary>
    [Fact]
    public async Task Say_whether_the_project_is_in_the_backlog()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();
        var created = await (await client.PostAsJsonAsync("/api/reviews", NewReview.Of(FakeCatalog.Unreviewed)))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();
        var projectId = created.GetProperty("project").GetProperty("id").GetGuid();

        (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(FakeCatalog.Unreviewed)))
            .EnsureSuccessStatusCode();
        var backlogged = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{id}");

        (await client.DeleteAsync($"/api/backlog/{projectId}")).EnsureSuccessStatusCode();
        var removed = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{id}");

        Assert.True(backlogged.GetProperty("inBacklog").GetBoolean());
        Assert.False(removed.GetProperty("inBacklog").GetBoolean());
    }

    /// <summary>Someone else's Backlog is theirs: the Project is shared, the entry is not.</summary>
    [Fact]
    public async Task Ignore_another_users_backlog()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();

        await using var mine = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        await using var theirs = new AmbrosiaApiFactory(connectionString, "7c9e4a11-0000-4000-8000-000000000abc");
        using var client = mine.CreateClient();
        using var other = theirs.CreateClient();
        var created = await (await client.PostAsJsonAsync("/api/reviews", NewReview.Of(FakeCatalog.Unreviewed)))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();

        (await other.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(FakeCatalog.Unreviewed)))
            .EnsureSuccessStatusCode();
        var review = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{created.GetProperty("id").GetGuid()}");

        Assert.False(review.GetProperty("inBacklog").GetBoolean());
    }

    [Fact]
    public async Task Do_not_return_a_review_belonging_to_a_different_user()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        var seeded = FixtureData.ReviewsFor(Guid.Parse(AmbrosiaApiFactory.DefaultUserId))[0];

        await using var factory = new AmbrosiaApiFactory(
            connectionString, "7c9e4a11-0000-4000-8000-000000000abc");
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/reviews/{seeded.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Do_not_return_a_review_that_does_not_exist()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/reviews/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
