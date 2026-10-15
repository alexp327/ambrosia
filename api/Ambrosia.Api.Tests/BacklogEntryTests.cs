using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Models;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

/// <summary>
/// One Backlog Entry, addressed by its Project: read, its Recommender edited,
/// and removed. Entries and Reviews are put in place through the API, as a
/// reviewer would put them there. ADR-0005.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class BacklogEntryTests(PostgresFixture postgres) : IDisposable
{
    private const string SomeoneElse = "7c9e4a11-0000-4000-8000-000000000abc";

    private static readonly ProjectCandidate Fresh = FakeCatalog.Unreviewed;

    /// <summary>Late on 1 March in UTC, so 2 March is the first day in the future.</summary>
    private static FixedClock Today => new(new DateTimeOffset(2026, 3, 1, 23, 0, 0, TimeSpan.Zero));

    private readonly List<AmbrosiaApiFactory> _factories = [];

    [Fact]
    public async Task An_entry_is_read_by_its_project()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var projectId = await AddAsync(client, Fresh, "A friend");

        var entry = await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}");

        Assert.Equal(projectId, entry.GetProperty("project").GetProperty("id").GetGuid());
        Assert.Equal(Fresh.Title, entry.GetProperty("project").GetProperty("title").GetString());
        Assert.Equal("A friend", entry.GetProperty("recommender").GetString());
        Assert.Equal(JsonValueKind.Null, entry.GetProperty("review").ValueKind);
    }

    /// <summary>A Redux Review starts from what was thought last time.</summary>
    [Fact]
    public async Task An_entry_of_a_reviewed_project_carries_the_review_summary()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var reviewed = await client.PostAsJsonAsync(
            "/api/reviews", NewReview.Of(Fresh, rating: 7, dateReviewed: "2025-11-02"));
        reviewed.EnsureSuccessStatusCode();
        var reviewId = (await reviewed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var projectId = await AddAsync(client, Fresh);

        var entry = await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}");

        var review = entry.GetProperty("review");
        Assert.Equal(reviewId, review.GetProperty("id").GetGuid());
        Assert.Equal(7, review.GetProperty("rating").GetInt32());
        Assert.Equal("2025-11-02", review.GetProperty("dateReviewed").GetString());
    }

    [Fact]
    public async Task The_list_carries_the_review_summary_where_there_is_one()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var reviewedCandidate = FakeCatalog.FixtureCandidates[0];
        (await client.PostAsJsonAsync("/api/reviews", NewReview.Of(reviewedCandidate, rating: 9)))
            .EnsureSuccessStatusCode();
        await AddAsync(client, reviewedCandidate);
        await AddAsync(client, Fresh);

        var entries = (await client.GetFromJsonAsync<JsonElement[]>("/api/backlog"))!;

        Assert.Equal(9, entries[0].GetProperty("review").GetProperty("rating").GetInt32());
        Assert.Equal(JsonValueKind.Null, entries[1].GetProperty("review").ValueKind);
    }

    /// <summary>Someone else's Review of the same Project is not the reviewer's to see.</summary>
    [Fact]
    public async Task Another_users_review_is_not_the_summary()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var mine = Client(connectionString);
        using var theirs = Client(connectionString, SomeoneElse);
        (await theirs.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh))).EnsureSuccessStatusCode();
        var projectId = await AddAsync(mine, Fresh);

        var entry = await mine.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}");

        Assert.Equal(JsonValueKind.Null, entry.GetProperty("review").ValueKind);
    }

    [Fact]
    public async Task A_project_not_in_the_backlog_is_not_found()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var reviewed = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));
        var projectId = await ProjectIdOf(reviewed);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/backlog/{projectId}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PatchAsJsonAsync($"/api/backlog/{projectId}", new { recommender = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/backlog/{projectId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/backlog/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Another_users_entry_is_not_found()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var mine = Client(connectionString);
        using var theirs = Client(connectionString, SomeoneElse);
        var projectId = await AddAsync(theirs, Fresh);

        Assert.Equal(HttpStatusCode.NotFound, (await mine.GetAsync($"/api/backlog/{projectId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await mine.DeleteAsync($"/api/backlog/{projectId}")).StatusCode);
        Assert.Single((await theirs.GetFromJsonAsync<JsonElement[]>("/api/backlog"))!);
    }

    [Fact]
    public async Task The_recommender_is_edited()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var projectId = await AddAsync(client, Fresh);

        var edited = await client.PatchAsJsonAsync($"/api/backlog/{projectId}", new { recommender = "My sister" });

        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(
            "My sister",
            (await edited.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("recommender").GetString());
        Assert.Equal(
            "My sister",
            (await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}"))
            .GetProperty("recommender").GetString());
    }

    [Fact]
    public async Task The_recommender_is_cleared_with_an_empty_string()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var projectId = await AddAsync(client, Fresh, "A friend");

        var edited = await client.PatchAsJsonAsync($"/api/backlog/{projectId}", new { recommender = "" });

        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(
            string.Empty,
            (await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}"))
            .GetProperty("recommender").GetString());
    }

    [Fact]
    public async Task An_edited_recommender_longer_than_two_hundred_characters_is_rejected()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var projectId = await AddAsync(client, Fresh, "A friend");

        var edited = await client.PatchAsJsonAsync(
            $"/api/backlog/{projectId}", new { recommender = new string('x', 201) });

        Assert.Equal(HttpStatusCode.BadRequest, edited.StatusCode);
        Assert.Equal(
            "A friend",
            (await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}"))
            .GetProperty("recommender").GetString());
    }

    [Fact]
    public async Task An_entry_is_not_priority_unless_added_as_one()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);

        var plain = await (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh)))
            .Content.ReadFromJsonAsync<JsonElement>();

        Assert.False(plain.GetProperty("priority").GetBoolean());
        var projectId = plain.GetProperty("project").GetProperty("id").GetGuid();
        Assert.False(
            (await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}")).GetProperty("priority").GetBoolean());
    }

    [Fact]
    public async Task An_entry_is_added_as_priority()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);

        var added = await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh, priority: true));

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var body = await added.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("priority").GetBoolean());
        var projectId = body.GetProperty("project").GetProperty("id").GetGuid();
        var entry = await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}");
        Assert.True(entry.GetProperty("priority").GetBoolean());
        Assert.True(Assert.Single((await client.GetFromJsonAsync<JsonElement[]>("/api/backlog"))!)
            .GetProperty("priority").GetBoolean());
    }

    [Fact]
    public async Task Priority_is_set_and_unset()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var projectId = await AddAsync(client, Fresh, "A friend");

        var marked = await client.PatchAsJsonAsync($"/api/backlog/{projectId}", new { priority = true });

        Assert.Equal(HttpStatusCode.OK, marked.StatusCode);
        Assert.True((await marked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("priority").GetBoolean());
        var entry = await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}");
        Assert.True(entry.GetProperty("priority").GetBoolean());
        // Left out, so left alone.
        Assert.Equal("A friend", entry.GetProperty("recommender").GetString());

        (await client.PatchAsJsonAsync($"/api/backlog/{projectId}", new { priority = false })).EnsureSuccessStatusCode();

        Assert.False(
            (await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}")).GetProperty("priority").GetBoolean());
    }

    [Fact]
    public async Task Editing_the_recommender_leaves_priority_alone()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var added = await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh, priority: true));
        var projectId = await ProjectIdOf(added);

        (await client.PatchAsJsonAsync($"/api/backlog/{projectId}", new { recommender = "My sister" }))
            .EnsureSuccessStatusCode();

        Assert.True(
            (await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}")).GetProperty("priority").GetBoolean());
    }

    [Fact]
    public async Task An_edit_with_nothing_in_it_is_rejected()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var projectId = await AddAsync(client, Fresh);

        var edited = await client.PatchAsJsonAsync($"/api/backlog/{projectId}", new { });

        Assert.Equal(HttpStatusCode.BadRequest, edited.StatusCode);
    }

    [Fact]
    public async Task An_entry_has_no_date_recommended_unless_added_with_one()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var projectId = await AddAsync(client, Fresh, "A friend");

        var entry = await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}");

        Assert.Equal(JsonValueKind.Null, entry.GetProperty("dateRecommended").ValueKind);
    }

    [Fact]
    public async Task An_entry_is_added_with_a_date_recommended()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);

        var added = await client.PostAsJsonAsync(
            "/api/backlog", NewBacklogEntry.Of(Fresh, "A friend", dateRecommended: "2026-03-01"));

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var body = await added.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2026-03-01", body.GetProperty("dateRecommended").GetString());
        var projectId = body.GetProperty("project").GetProperty("id").GetGuid();
        Assert.Equal(
            "2026-03-01",
            (await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}"))
            .GetProperty("dateRecommended").GetString());
        Assert.Equal(
            "2026-03-01",
            Assert.Single((await client.GetFromJsonAsync<JsonElement[]>("/api/backlog"))!)
            .GetProperty("dateRecommended").GetString());
    }

    /// <summary>Today is the latest a recommendation can have been made.</summary>
    [Fact]
    public async Task An_entry_is_added_with_today_as_its_date_recommended()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, time: Today);

        var added = await client.PostAsJsonAsync(
            "/api/backlog", NewBacklogEntry.Of(Fresh, dateRecommended: "2026-03-01"));

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
    }

    [Theory]
    [InlineData("2026-03-02")]
    [InlineData("2026-02-30")]
    [InlineData("3/1/2026")]
    [InlineData("2026")]
    public async Task An_entry_with_a_future_or_malformed_date_recommended_is_not_added(string dateRecommended)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, time: Today);

        var added = await client.PostAsJsonAsync(
            "/api/backlog", NewBacklogEntry.Of(Fresh, dateRecommended: dateRecommended));

        Assert.Equal(HttpStatusCode.BadRequest, added.StatusCode);
        var problem = await added.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("dateRecommended", out _));
        Assert.Empty((await client.GetFromJsonAsync<JsonElement[]>("/api/backlog"))!);
    }

    [Fact]
    public async Task The_date_recommended_is_set_corrected_and_cleared()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var projectId = await ProjectIdOf(await client.PostAsJsonAsync(
            "/api/backlog", NewBacklogEntry.Of(Fresh, "A friend", priority: true)));

        var set = await client.PatchAsJsonAsync($"/api/backlog/{projectId}", new { dateRecommended = "2026-02-01" });

        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        Assert.Equal(
            "2026-02-01",
            (await set.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("dateRecommended").GetString());
        var entry = await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}");
        Assert.Equal("2026-02-01", entry.GetProperty("dateRecommended").GetString());
        // Left out, so left alone.
        Assert.Equal("A friend", entry.GetProperty("recommender").GetString());
        Assert.True(entry.GetProperty("priority").GetBoolean());

        (await client.PatchAsJsonAsync($"/api/backlog/{projectId}", new { dateRecommended = "2026-01-15" }))
            .EnsureSuccessStatusCode();
        Assert.Equal(
            "2026-01-15",
            (await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}"))
            .GetProperty("dateRecommended").GetString());

        (await client.PatchAsJsonAsync($"/api/backlog/{projectId}", new { dateRecommended = "" }))
            .EnsureSuccessStatusCode();
        Assert.Equal(
            JsonValueKind.Null,
            (await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}"))
            .GetProperty("dateRecommended").ValueKind);
    }

    [Fact]
    public async Task Editing_the_recommender_leaves_the_date_recommended_alone()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var projectId = await ProjectIdOf(await client.PostAsJsonAsync(
            "/api/backlog", NewBacklogEntry.Of(Fresh, dateRecommended: "2026-02-01")));

        (await client.PatchAsJsonAsync($"/api/backlog/{projectId}", new { recommender = "My sister" }))
            .EnsureSuccessStatusCode();

        Assert.Equal(
            "2026-02-01",
            (await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}"))
            .GetProperty("dateRecommended").GetString());
    }

    [Theory]
    [InlineData("2026-03-02")]
    [InlineData("2026-02-30")]
    [InlineData("3/1/2026")]
    public async Task An_edit_to_a_future_or_malformed_date_recommended_is_rejected(string dateRecommended)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, time: Today);
        var projectId = await ProjectIdOf(await client.PostAsJsonAsync(
            "/api/backlog", NewBacklogEntry.Of(Fresh, dateRecommended: "2026-02-01")));

        var edited = await client.PatchAsJsonAsync($"/api/backlog/{projectId}", new { dateRecommended });

        Assert.Equal(HttpStatusCode.BadRequest, edited.StatusCode);
        var problem = await edited.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("dateRecommended", out _));
        Assert.Equal(
            "2026-02-01",
            (await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}"))
            .GetProperty("dateRecommended").GetString());
    }

    /// <summary>A fresh entry is a fresh decision.</summary>
    [Fact]
    public async Task Removing_and_adding_again_resets_priority()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var projectId = await ProjectIdOf(
            await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh, priority: true)));
        (await client.DeleteAsync($"/api/backlog/{projectId}")).EnsureSuccessStatusCode();

        var again = await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh));

        Assert.False((await again.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("priority").GetBoolean());
    }

    /// <summary>Clearing the Backlog never touches a judgment. ADR-0012.</summary>
    [Fact]
    public async Task Removing_an_entry_keeps_the_project_and_the_review()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var reviewed = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));
        var reviewId = (await reviewed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var projectId = await AddAsync(client, Fresh);

        var removed = await client.DeleteAsync($"/api/backlog/{projectId}");

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<JsonElement[]>("/api/backlog"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/backlog/{projectId}")).StatusCode);
        var review = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{reviewId}");
        Assert.Equal(projectId, review.GetProperty("project").GetProperty("id").GetGuid());
    }

    /// <summary>Losing a Review is not losing the intention to listen again.</summary>
    [Fact]
    public async Task Deleting_a_review_keeps_the_entry()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var reviewed = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));
        var reviewId = (await reviewed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var projectId = await AddAsync(client, Fresh, "A friend");

        (await client.DeleteAsync($"/api/reviews/{reviewId}")).EnsureSuccessStatusCode();

        var entry = await client.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}");
        Assert.Equal("A friend", entry.GetProperty("recommender").GetString());
        Assert.Equal(JsonValueKind.Null, entry.GetProperty("review").ValueKind);
    }

    /// <summary>Changing one's mind costs nothing: the Project row is reused.</summary>
    [Fact]
    public async Task A_removed_project_can_be_added_again()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var projectId = await AddAsync(client, Fresh, "A friend");
        (await client.DeleteAsync($"/api/backlog/{projectId}")).EnsureSuccessStatusCode();

        var again = await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh, "Someone else"));

        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        Assert.Equal(projectId, await ProjectIdOf(again));
        var entry = Assert.Single((await client.GetFromJsonAsync<JsonElement[]>("/api/backlog"))!);
        Assert.Equal("Someone else", entry.GetProperty("recommender").GetString());
    }

    private static async Task<Guid> AddAsync(HttpClient client, ProjectCandidate candidate, string? recommender = null)
    {
        var added = await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(candidate, recommender));
        added.EnsureSuccessStatusCode();
        return await ProjectIdOf(added);
    }

    private static async Task<Guid> ProjectIdOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("project").GetProperty("id").GetGuid();

    private HttpClient Client(string connectionString, string? userId = null, TimeProvider? time = null)
    {
        var factory = new AmbrosiaApiFactory(connectionString, userId ?? AmbrosiaApiFactory.DefaultUserId, time: time);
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
