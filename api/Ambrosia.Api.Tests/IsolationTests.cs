using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Models;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

/// <summary>
/// One User's library is invisible to another, endpoint by endpoint. Projects
/// are shared; Reviews, Backlog Entries and everything derived from them are
/// not. Reaching for another User's Review or entry has to look exactly like
/// reaching for one that does not exist, or the answer itself is the leak.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class IsolationTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string UserA = "user_test_isolation_a";
    private const string UserB = "user_test_isolation_b";

    private static readonly ProjectCandidate Shared = FakeCatalog.Unreviewed;
    private static readonly ProjectCandidate Other = FakeCatalog.FixtureCandidates[0];

    private AmbrosiaApiFactory _factory = null!;
    private HttpClient _a = null!;
    private HttpClient _b = null!;

    public async Task InitializeAsync()
    {
        _factory = new AmbrosiaApiFactory(await postgres.CreateMigratedDatabaseAsync());
        _a = _factory.CreateClientFor(UserA);
        _b = _factory.CreateClientFor(UserB);
    }

    public async Task DisposeAsync()
    {
        _a.Dispose();
        _b.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Reading_another_users_review_looks_like_reading_none()
    {
        var theirs = await ReviewAsync(_a, Shared);

        await AssertLooksMissingAsync(
            await _b.GetAsync($"/api/reviews/{theirs}"),
            await _b.GetAsync($"/api/reviews/{Guid.NewGuid()}"));
    }

    [Fact]
    public async Task Editing_another_users_review_looks_like_editing_none_and_changes_nothing()
    {
        var theirs = await ReviewAsync(_a, Shared);

        await AssertLooksMissingAsync(
            await _b.PatchAsJsonAsync($"/api/reviews/{theirs}", new { rating = 1, notes = "Mine now" }),
            await _b.PatchAsJsonAsync($"/api/reviews/{Guid.NewGuid()}", new { rating = 1, notes = "Mine now" }));

        var unchanged = await _a.GetFromJsonAsync<JsonElement>($"/api/reviews/{theirs}");
        Assert.Equal(8, unchanged.GetProperty("rating").GetInt32());
        Assert.Equal("Everything I thought about it.", unchanged.GetProperty("notes").GetString());
    }

    [Fact]
    public async Task Deleting_another_users_review_looks_like_deleting_none_and_removes_nothing()
    {
        var theirs = await ReviewAsync(_a, Shared);

        await AssertLooksMissingAsync(
            await _b.DeleteAsync($"/api/reviews/{theirs}"),
            await _b.DeleteAsync($"/api/reviews/{Guid.NewGuid()}"));

        Assert.Equal(HttpStatusCode.OK, (await _a.GetAsync($"/api/reviews/{theirs}")).StatusCode);
    }

    [Fact]
    public async Task Each_user_lists_only_their_own_reviews()
    {
        var mine = await ReviewAsync(_a, Shared);
        var theirs = await ReviewAsync(_b, Other);

        Assert.Equal([mine], (await _a.ListReviewsAsync()).Select(IdOf));
        Assert.Equal([theirs], (await _b.ListReviewsAsync()).Select(IdOf));
    }

    [Fact]
    public async Task Each_user_lists_only_their_own_backlog()
    {
        var mine = await BacklogAsync(_a, Shared);
        var theirs = await BacklogAsync(_b, Other);

        Assert.Equal([mine], (await _a.ListBacklogAsync()).Select(ProjectIdOf));
        Assert.Equal([theirs], (await _b.ListBacklogAsync()).Select(ProjectIdOf));
    }

    /// <summary>
    /// A Project only another User has backlogged is, to this User, a Project
    /// not in their Backlog, which is itself a Project they could know about.
    /// So it is compared with a stored Project neither of them has backlogged.
    /// </summary>
    [Fact]
    public async Task Reaching_another_users_entry_looks_like_reaching_none_and_touches_nothing()
    {
        var theirs = await BacklogAsync(_a, Shared, recommender: "A's friend");
        var nobodys = await BacklogAsync(_a, Other);
        (await _a.DeleteAsync($"/api/backlog/{nobodys}")).EnsureSuccessStatusCode();

        await AssertLooksMissingAsync(
            await _b.GetAsync($"/api/backlog/{theirs}"),
            await _b.GetAsync($"/api/backlog/{nobodys}"));
        await AssertLooksMissingAsync(
            await _b.PatchAsJsonAsync($"/api/backlog/{theirs}", new { recommender = "B's friend", priority = true }),
            await _b.PatchAsJsonAsync($"/api/backlog/{nobodys}", new { recommender = "B's friend", priority = true }));
        await AssertLooksMissingAsync(
            await _b.DeleteAsync($"/api/backlog/{theirs}"),
            await _b.DeleteAsync($"/api/backlog/{nobodys}"));

        var unchanged = await _a.GetFromJsonAsync<JsonElement>($"/api/backlog/{theirs}");
        Assert.Equal("A's friend", unchanged.GetProperty("recommender").GetString());
        Assert.False(unchanged.GetProperty("priority").GetBoolean());
    }

    /// <summary>Where both Users have backlogged a Project, the Project's address reaches only the caller's entry.</summary>
    [Fact]
    public async Task Changing_a_shared_projects_entry_changes_only_the_users_own()
    {
        var projectId = await BacklogAsync(_a, Shared, recommender: "A's friend");
        await BacklogAsync(_b, Shared, recommender: "B's friend");

        (await _b.PatchAsJsonAsync($"/api/backlog/{projectId}", new { recommender = "B's sister", priority = true }))
            .EnsureSuccessStatusCode();

        var a = await _a.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}");
        var b = await _b.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}");
        Assert.Equal("A's friend", a.GetProperty("recommender").GetString());
        Assert.False(a.GetProperty("priority").GetBoolean());
        Assert.Equal("B's sister", b.GetProperty("recommender").GetString());

        (await _b.DeleteAsync($"/api/backlog/{projectId}")).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.NotFound, (await _b.GetAsync($"/api/backlog/{projectId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _a.GetAsync($"/api/backlog/{projectId}")).StatusCode);
    }

    [Fact]
    public async Task Random_picks_only_from_the_users_own_backlog()
    {
        await BacklogAsync(_a, Shared);

        Assert.Equal(HttpStatusCode.NotFound, (await _b.GetAsync("/api/backlog/random")).StatusCode);

        var theirs = await BacklogAsync(_b, Other);
        for (var i = 0; i < 5; i++)
        {
            var picked = await _b.GetFromJsonAsync<JsonElement>("/api/backlog/random");
            Assert.Equal(theirs, picked.GetProperty("project").GetProperty("id").GetGuid());
        }
    }

    /// <summary>
    /// Picker values come from the requesting User's own Reviews and Backlog:
    /// another User's Recommenders are their friends' names.
    /// </summary>
    [Fact]
    public async Task Picker_values_come_only_from_the_users_own_library()
    {
        await ReviewAsync(_a, Shared, recommender: "A's reviewing friend");
        await BacklogAsync(_a, Other, recommender: "A's backlogging friend");
        await ReviewAsync(_b, Other, recommender: "B's reviewing friend");
        await BacklogAsync(_b, Shared, recommender: "B's backlogging friend");

        var reviewValues = await _b.GetFromJsonAsync<JsonElement>("/api/reviews/picker-values");
        var backlogValues = await _b.GetFromJsonAsync<JsonElement>("/api/backlog/picker-values");

        Assert.Equal([Other.Artist], Strings(reviewValues, "artists"));
        Assert.Equal(["B's backlogging friend", "B's reviewing friend"], Strings(reviewValues, "recommenders"));
        Assert.Equal([Shared.Artist], Strings(backlogValues, "artists"));
        Assert.Equal(["B's backlogging friend"], Strings(backlogValues, "recommenders"));
    }

    private static string[] Strings(JsonElement values, string name) =>
        [.. values.GetProperty(name).EnumerateArray().Select(value => value.GetString()!)];

    /// <summary>Search results carry the requesting User's Review and entry of a candidate, never another's.</summary>
    [Fact]
    public async Task Search_marks_only_the_users_own_review_and_entry()
    {
        await ReviewAsync(_a, Shared);
        await BacklogAsync(_a, Shared);

        var asB = Assert.Single(
            await _b.GetFromJsonAsync<JsonElement[]>($"/api/projects/search?query={Uri.EscapeDataString(Shared.Title)}")
            ?? []);
        var asA = Assert.Single(
            await _a.GetFromJsonAsync<JsonElement[]>($"/api/projects/search?query={Uri.EscapeDataString(Shared.Title)}")
            ?? []);

        Assert.Equal(JsonValueKind.Null, asB.GetProperty("existingReviewId").ValueKind);
        Assert.Equal(JsonValueKind.Null, asB.GetProperty("backlogEntry").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, asA.GetProperty("existingReviewId").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, asA.GetProperty("backlogEntry").ValueKind);
    }

    /// <summary>
    /// Both Users review one Project and both backlog it: one Project, two
    /// Reviews, two entries, and each User's second attempt is refused only by
    /// their own first.
    /// </summary>
    [Fact]
    public async Task Two_users_review_and_backlog_one_shared_project()
    {
        var reviewedByA = await _a.PostAsJsonAsync("/api/reviews", NewReview.Of(Shared));
        var reviewedByB = await _b.PostAsJsonAsync("/api/reviews", NewReview.Of(Shared));
        var backloggedByA = await _a.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Shared));
        var backloggedByB = await _b.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Shared));

        HttpResponseMessage[] responses = [reviewedByA, reviewedByB, backloggedByA, backloggedByB];
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));

        var bodies = await Task.WhenAll(responses.Select(r => r.Content.ReadFromJsonAsync<JsonElement>()));
        Assert.Single(bodies.Select(b => b.GetProperty("project").GetProperty("id").GetGuid()).Distinct());
        var reviewIdOfB = IdOf(bodies[1]);
        Assert.NotEqual(IdOf(bodies[0]), reviewIdOfB);

        var secondReviewByB = await _b.PostAsJsonAsync("/api/reviews", NewReview.Of(Shared));
        Assert.Equal(HttpStatusCode.Conflict, secondReviewByB.StatusCode);
        Assert.Equal(
            reviewIdOfB,
            (await secondReviewByB.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("existingReviewId").GetGuid());
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await _b.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Shared))).StatusCode);

        Assert.Single(await _a.ListReviewsAsync());
        Assert.Single(await _b.ListReviewsAsync());
        Assert.Single(await _a.ListBacklogAsync());
        Assert.Single(await _b.ListBacklogAsync());
    }

    /// <summary>
    /// "In Backlog" is about the requesting User's Backlog, in every answer
    /// that carries it and in the list's filter.
    /// </summary>
    [Fact]
    public async Task In_backlog_counts_only_the_users_own_backlog()
    {
        await BacklogAsync(_a, Shared);

        var created = await (await _b.PostAsJsonAsync("/api/reviews", NewReview.Of(Shared)))
            .Content.ReadFromJsonAsync<JsonElement>();
        var id = IdOf(created);
        var edited = await (await _b.PatchAsJsonAsync($"/api/reviews/{id}", new { rating = 3 }))
            .Content.ReadFromJsonAsync<JsonElement>();

        Assert.False(created.GetProperty("inBacklog").GetBoolean());
        Assert.False(edited.GetProperty("inBacklog").GetBoolean());
        Assert.False((await _b.GetFromJsonAsync<JsonElement>($"/api/reviews/{id}")).GetProperty("inBacklog").GetBoolean());
        Assert.False(Assert.Single(await _b.ListReviewsAsync()).GetProperty("inBacklog").GetBoolean());
        Assert.Empty(await _b.ListReviewsAsync("inBacklog=yes"));
        Assert.Single(await _b.ListReviewsAsync("inBacklog=no"));
    }

    /// <summary>
    /// The Backlog's reviewed summary is about the requesting User's Reviews,
    /// in every answer that carries it and in the list's filter.
    /// </summary>
    [Fact]
    public async Task Reviewed_counts_only_the_users_own_reviews()
    {
        await ReviewAsync(_a, Shared);
        var projectId = await BacklogAsync(_b, Shared);

        var read = await _b.GetFromJsonAsync<JsonElement>($"/api/backlog/{projectId}");
        var edited = await _b.PatchAsJsonAsync($"/api/backlog/{projectId}", new { recommender = "B's friend" });
        var picked = await _b.GetFromJsonAsync<JsonElement>("/api/backlog/random");

        Assert.Equal(JsonValueKind.Null, read.GetProperty("review").ValueKind);
        Assert.Equal(
            JsonValueKind.Null,
            (await edited.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("review").ValueKind);
        Assert.Equal(JsonValueKind.Null, picked.GetProperty("review").ValueKind);
        Assert.Equal(JsonValueKind.Null, Assert.Single(await _b.ListBacklogAsync()).GetProperty("review").ValueKind);
        Assert.Empty(await _b.ListBacklogAsync("reviewed=yes"));
        Assert.Single(await _b.ListBacklogAsync("reviewed=no"));
    }

    /// <summary>
    /// Same status, same headers that describe the body, same body: nothing a
    /// caller can read tells the two apart.
    /// </summary>
    private static async Task AssertLooksMissingAsync(HttpResponseMessage crossUser, HttpResponseMessage nonexistent)
    {
        Assert.Equal(HttpStatusCode.NotFound, nonexistent.StatusCode);
        Assert.Equal(nonexistent.StatusCode, crossUser.StatusCode);
        Assert.Equal(nonexistent.Content.Headers.ContentType, crossUser.Content.Headers.ContentType);
        Assert.Equal(await nonexistent.Content.ReadAsStringAsync(), await crossUser.Content.ReadAsStringAsync());
    }

    private static Guid IdOf(JsonElement row) => row.GetProperty("id").GetGuid();

    private static Guid ProjectIdOf(JsonElement row) => row.GetProperty("project").GetProperty("id").GetGuid();

    private static async Task<Guid> ProjectIdOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("project").GetProperty("id").GetGuid();

    private static async Task<Guid> BacklogAsync(HttpClient client, ProjectCandidate candidate, string? recommender = null)
    {
        var response = await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(candidate, recommender));
        response.EnsureSuccessStatusCode();
        return await ProjectIdOf(response);
    }

    private static async Task<Guid> ReviewAsync(
        HttpClient client,
        ProjectCandidate candidate,
        string recommender = "A friend")
    {
        var response = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(candidate, recommender: recommender));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }
}
