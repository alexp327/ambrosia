using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Data;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class ReviewEditTests(PostgresFixture postgres) : IDisposable
{
    private readonly List<AmbrosiaApiFactory> _factories = [];

    private static readonly Guid UserId = Guid.Parse(AmbrosiaApiFactory.DefaultUserId);

    [Fact]
    public async Task Change_every_authored_field_and_show_it_on_a_later_read()
    {
        using var client = await ClientAsync();
        var id = FixtureData.ReviewsFor(UserId)[0].Id;

        var response = await client.PatchAsJsonAsync($"/api/reviews/{id}", new
        {
            rating = 3,
            notes = "Revised after a second listen.",
            highlights = "Track four",
            recommender = "A colleague",
            dateReviewed = "2026-02-20",
            ownedPhysically = false,
        });

        response.EnsureSuccessStatusCode();

        var review = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{id}");
        Assert.Equal(3, review.GetProperty("rating").GetInt32());
        Assert.Equal("Revised after a second listen.", review.GetProperty("notes").GetString());
        Assert.Equal("Track four", review.GetProperty("highlights").GetString());
        Assert.Equal("A colleague", review.GetProperty("recommender").GetString());
        Assert.Equal("2026-02-20", review.GetProperty("dateReviewed").GetString());
        Assert.False(review.GetProperty("ownedPhysically").GetBoolean());
    }

    /// <summary>
    /// The redux flag is gone: marking for redux is adding to the Backlog, so
    /// an edit that still sends the flag marks nothing. ADR-0012.
    /// </summary>
    [Fact]
    public async Task Ignore_the_old_redux_flag()
    {
        using var client = await ClientAsync();
        var id = FixtureData.ReviewsFor(UserId)[0].Id;

        var response = await client.PatchAsJsonAsync($"/api/reviews/{id}", new { needsReduxReview = true });

        response.EnsureSuccessStatusCode();
        var review = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(review.TryGetProperty("needsReduxReview", out _));
        Assert.False(review.GetProperty("inBacklog").GetBoolean());
    }

    [Fact]
    public async Task Say_an_edited_review_is_still_in_the_backlog()
    {
        using var client = await ClientAsync();
        var created = await (await client.PostAsJsonAsync("/api/reviews", NewReview.Of(FakeCatalog.Unreviewed)))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();
        (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(FakeCatalog.Unreviewed)))
            .EnsureSuccessStatusCode();

        var response = await client.PatchAsJsonAsync(
            $"/api/reviews/{created.GetProperty("id").GetGuid()}", new { rating = 9 });

        response.EnsureSuccessStatusCode();
        Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("inBacklog").GetBoolean());
    }

    [Fact]
    public async Task Leave_alone_every_field_the_request_did_not_supply()
    {
        using var client = await ClientAsync();
        var seeded = FixtureData.ReviewsFor(UserId)[0];

        var response = await client.PatchAsJsonAsync($"/api/reviews/{seeded.Id}", new { rating = 7 });

        response.EnsureSuccessStatusCode();

        var review = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{seeded.Id}");
        Assert.Equal(7, review.GetProperty("rating").GetInt32());
        Assert.Equal(seeded.Notes, review.GetProperty("notes").GetString());
        Assert.Equal(seeded.Recommender, review.GetProperty("recommender").GetString());
        Assert.Equal(seeded.OwnedPhysically, review.GetProperty("ownedPhysically").GetBoolean());
    }

    [Fact]
    public async Task Clear_free_text_when_it_is_supplied_as_empty()
    {
        using var client = await ClientAsync();
        var id = FixtureData.ReviewsFor(UserId)[0].Id;

        var response = await client.PatchAsJsonAsync($"/api/reviews/{id}", new { notes = "" });

        response.EnsureSuccessStatusCode();

        var review = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{id}");
        Assert.Equal(string.Empty, review.GetProperty("notes").GetString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(-1)]
    public async Task Reject_a_rating_outside_one_to_ten_and_persist_nothing(int rating)
    {
        using var client = await ClientAsync();
        var seeded = FixtureData.ReviewsFor(UserId)[0];

        var response = await client.PatchAsJsonAsync(
            $"/api/reviews/{seeded.Id}", new { rating, notes = "Should not be saved." });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var review = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{seeded.Id}");
        Assert.Equal(seeded.Rating, review.GetProperty("rating").GetInt32());
        Assert.Equal(seeded.Notes, review.GetProperty("notes").GetString());
    }

    [Fact]
    public async Task Do_not_edit_a_review_belonging_to_a_different_user()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        var seeded = FixtureData.ReviewsFor(UserId)[0];

        await using var factory = new AmbrosiaApiFactory(
            connectionString, "7c9e4a11-0000-4000-8000-000000000abc");
        using var client = factory.CreateClient();

        var response = await client.PatchAsJsonAsync($"/api/reviews/{seeded.Id}", new { rating = 1 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<HttpClient> ClientAsync()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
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
