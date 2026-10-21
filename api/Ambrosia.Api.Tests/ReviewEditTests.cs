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
    [Fact]
    public async Task Change_every_authored_field_and_show_it_on_a_later_read()
    {
        using var client = await ClientAsync();
        var id = Seeded.Reviews[0].Id;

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
        var id = Seeded.Reviews[0].Id;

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

    /// <summary>
    /// A Redux Review is why it was backlogged, so revising one asks, before
    /// saving, whether to take it out.
    /// </summary>
    [Fact]
    public async Task Take_a_project_out_of_the_backlog_when_a_revision_asks_to()
    {
        using var client = await ClientAsync();
        var created = await (await client.PostAsJsonAsync("/api/reviews", NewReview.Of(FakeCatalog.Unreviewed)))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();
        (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(FakeCatalog.Unreviewed)))
            .EnsureSuccessStatusCode();
        var backlogged = (await client.ListBacklogAsync()).Length;

        var response = await client.PatchAsJsonAsync(
            $"/api/reviews/{created.GetProperty("id").GetGuid()}", new { rating = 9, removeFromBacklog = true });

        response.EnsureSuccessStatusCode();
        Assert.False((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("inBacklog").GetBoolean());
        Assert.Equal(backlogged - 1, (await client.ListBacklogAsync()).Length);
    }

    [Fact]
    public async Task Save_a_revision_that_asks_to_leave_a_backlog_it_is_not_in()
    {
        using var client = await ClientAsync();

        var response = await client.PatchAsJsonAsync(
            $"/api/reviews/{Seeded.Reviews[0].Id}", new { rating = 9, removeFromBacklog = true });

        response.EnsureSuccessStatusCode();
        Assert.False((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("inBacklog").GetBoolean());
    }

    [Fact]
    public async Task Leave_alone_every_field_the_request_did_not_supply()
    {
        using var client = await ClientAsync();
        var seeded = Seeded.Reviews[0];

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
        var id = Seeded.Reviews[0].Id;

        var response = await client.PatchAsJsonAsync($"/api/reviews/{id}", new { notes = "" });

        response.EnsureSuccessStatusCode();

        var review = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{id}");
        Assert.Equal(string.Empty, review.GetProperty("notes").GetString());
    }

    [Fact]
    public async Task The_date_recommended_is_set_corrected_and_cleared()
    {
        using var client = await ClientAsync();
        var seeded = Seeded.Reviews[0];

        var set = await client.PatchAsJsonAsync($"/api/reviews/{seeded.Id}", new { dateRecommended = "2026-01-01" });

        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        Assert.Equal(
            "2026-01-01",
            (await set.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("dateRecommended").GetString());
        var review = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{seeded.Id}");
        Assert.Equal("2026-01-01", review.GetProperty("dateRecommended").GetString());
        // Left out, so left alone.
        Assert.Equal(seeded.Recommender, review.GetProperty("recommender").GetString());

        (await client.PatchAsJsonAsync($"/api/reviews/{seeded.Id}", new { dateRecommended = "2025-12-24" }))
            .EnsureSuccessStatusCode();
        Assert.Equal(
            "2025-12-24",
            (await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{seeded.Id}"))
            .GetProperty("dateRecommended").GetString());

        (await client.PatchAsJsonAsync($"/api/reviews/{seeded.Id}", new { rating = 2 })).EnsureSuccessStatusCode();
        Assert.Equal(
            "2025-12-24",
            (await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{seeded.Id}"))
            .GetProperty("dateRecommended").GetString());

        (await client.PatchAsJsonAsync($"/api/reviews/{seeded.Id}", new { dateRecommended = "" }))
            .EnsureSuccessStatusCode();
        Assert.Equal(
            JsonValueKind.Null,
            (await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{seeded.Id}"))
            .GetProperty("dateRecommended").ValueKind);
    }

    /// <summary>
    /// Revising a Review is a Redux Review of what was recorded, not a fresh
    /// start: the Backlog's Date Recommended never overwrites it.
    /// </summary>
    [Fact]
    public async Task Editing_a_review_of_a_backlogged_project_does_not_take_its_date_recommended()
    {
        using var client = await ClientAsync();
        var created = await (await client.PostAsJsonAsync(
                "/api/reviews", NewReview.Of(FakeCatalog.Unreviewed, dateRecommended: "2026-01-10")))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();
        (await client.PostAsJsonAsync(
                "/api/backlog", NewBacklogEntry.Of(FakeCatalog.Unreviewed, dateRecommended: "2026-02-20")))
            .EnsureSuccessStatusCode();

        var edited = await client.PatchAsJsonAsync(
            $"/api/reviews/{created.GetProperty("id").GetGuid()}", new { rating = 9 });

        edited.EnsureSuccessStatusCode();
        Assert.Equal(
            "2026-01-10",
            (await edited.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("dateRecommended").GetString());
    }

    [Theory]
    [InlineData("2026-03-02")]
    [InlineData("2026-02-30")]
    [InlineData("3/1/2026")]
    public async Task An_edit_to_a_future_or_malformed_date_recommended_is_rejected(string dateRecommended)
    {
        using var client = await ClientAsync(Today);
        var seeded = Seeded.Reviews[0];
        (await client.PatchAsJsonAsync($"/api/reviews/{seeded.Id}", new { dateRecommended = "2026-01-01" }))
            .EnsureSuccessStatusCode();

        var edited = await client.PatchAsJsonAsync(
            $"/api/reviews/{seeded.Id}", new { dateRecommended, notes = "Should not be saved." });

        Assert.Equal(HttpStatusCode.BadRequest, edited.StatusCode);
        var problem = await edited.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("dateRecommended", out _));
        var review = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{seeded.Id}");
        Assert.Equal("2026-01-01", review.GetProperty("dateRecommended").GetString());
        Assert.Equal(seeded.Notes, review.GetProperty("notes").GetString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(-1)]
    public async Task Reject_a_rating_outside_one_to_ten_and_persist_nothing(int rating)
    {
        using var client = await ClientAsync();
        var seeded = Seeded.Reviews[0];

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
        var seeded = Seeded.Reviews[0];

        await using var factory = new AmbrosiaApiFactory(connectionString);
        using var client = factory.CreateClientFor("user_test_someone_else");

        var response = await client.PatchAsJsonAsync($"/api/reviews/{seeded.Id}", new { rating = 1 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>Late on 1 March in UTC, so 2 March is the first day in the future.</summary>
    private static FixedClock Today => new(new DateTimeOffset(2026, 3, 1, 23, 0, 0, TimeSpan.Zero));

    private async Task<HttpClient> ClientAsync(TimeProvider? time = null)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        var factory = new AmbrosiaApiFactory(connectionString, time: time);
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
