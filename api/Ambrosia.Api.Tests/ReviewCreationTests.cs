using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Data;
using Ambrosia.Api.Models;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class ReviewCreationTests(PostgresFixture postgres) : IDisposable
{
    private const string SomeoneElse = "user_test_someone_else";

    /// <summary>The candidate no fixture Project exists for, so saving creates one.</summary>
    private static readonly ProjectCandidate Fresh = FakeCatalog.Unreviewed;

    /// <summary>Late on 1 March in UTC, so 2 March is the first day in the future.</summary>
    private static FixedClock Today => new(new DateTimeOffset(2026, 3, 1, 23, 0, 0, TimeSpan.Zero));

    private readonly List<AmbrosiaApiFactory> _factories = [];

    [Fact]
    public async Task Read_a_created_review_back_with_every_field_intact()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        var created = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var review = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{id}");
        Assert.Equal(8, review.GetProperty("rating").GetInt32());
        Assert.Equal("Everything I thought about it.", review.GetProperty("notes").GetString());
        Assert.Equal("The closing track", review.GetProperty("highlights").GetString());
        Assert.Equal("A friend", review.GetProperty("recommender").GetString());
        Assert.Equal("2026-03-04", review.GetProperty("dateReviewed").GetString());
        Assert.True(review.GetProperty("ownedPhysically").GetBoolean());
        Assert.False(review.GetProperty("inBacklog").GetBoolean());
    }

    [Fact]
    public async Task A_review_has_no_date_recommended_unless_written_with_one()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        var created = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));

        Assert.Equal(
            JsonValueKind.Null,
            (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("dateRecommended").ValueKind);
    }

    [Fact]
    public async Task A_review_is_written_with_a_date_recommended()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        var created = await client.PostAsJsonAsync(
            "/api/reviews", NewReview.Of(Fresh, dateRecommended: "2026-02-14"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2026-02-14", body.GetProperty("dateRecommended").GetString());
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal(
            "2026-02-14",
            (await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{id}")).GetProperty("dateRecommended").GetString());
        Assert.Equal(
            "2026-02-14",
            Assert.Single((await client.ListReviewsAsync())!)
            .GetProperty("dateRecommended").GetString());
    }

    /// <summary>Today is the latest a recommendation can have been made.</summary>
    [Fact]
    public async Task A_review_is_written_with_today_as_its_date_recommended()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId, time: Today);

        var created = await client.PostAsJsonAsync(
            "/api/reviews", NewReview.Of(Fresh, dateRecommended: "2026-03-01"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
    }

    [Theory]
    [InlineData("2026-03-02")]
    [InlineData("2026-02-30")]
    [InlineData("3/1/2026")]
    [InlineData("2026")]
    public async Task A_review_with_a_future_or_malformed_date_recommended_is_not_saved(string dateRecommended)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId, time: Today);

        var created = await client.PostAsJsonAsync(
            "/api/reviews", NewReview.Of(Fresh, dateRecommended: dateRecommended));

        Assert.Equal(HttpStatusCode.BadRequest, created.StatusCode);
        var problem = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("dateRecommended", out _));
        Assert.Empty((await client.ListReviewsAsync())!);
    }

    /// <summary>
    /// The redux flag is gone: marking for redux is adding to the Backlog, so
    /// a new Review that still sends the flag marks nothing. ADR-0012.
    /// </summary>
    [Fact]
    public async Task Ignore_the_old_redux_flag()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        var created = await client.PostAsJsonAsync("/api/reviews", new
        {
            project = NewReview.Project(Fresh),
            rating = 8,
            dateReviewed = "2026-03-04",
            ownedPhysically = false,
            needsReduxReview = true,
        });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var review = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(review.TryGetProperty("needsReduxReview", out _));
        Assert.False(review.GetProperty("inBacklog").GetBoolean());
        Assert.Empty(await client.ListBacklogAsync());
    }

    /// <summary>
    /// Reviewing a backlogged Project leaves it there: only the reviewer takes
    /// it out. The new Review says it is still in.
    /// </summary>
    [Fact]
    public async Task Say_a_new_review_of_a_backlogged_project_is_in_the_backlog()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh))).EnsureSuccessStatusCode();

        var created = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.True((await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("inBacklog").GetBoolean());
    }

    /// <summary>
    /// The reviewer said, before saving, to take it out: the Review and the
    /// removal are one request, so the response already says it is gone.
    /// </summary>
    [Fact]
    public async Task Take_a_project_out_of_the_backlog_when_its_first_review_asks_to()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh))).EnsureSuccessStatusCode();

        var created = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh, removeFromBacklog: true));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.False((await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("inBacklog").GetBoolean());
        Assert.Empty(await client.ListBacklogAsync());
    }

    /// <summary>
    /// Already gone — taken out in another tab, or never in — is what the
    /// reviewer asked for, so the Review saves.
    /// </summary>
    [Fact]
    public async Task Save_a_review_that_asks_to_leave_a_backlog_it_is_not_in()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        var created = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh, removeFromBacklog: true));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.False((await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("inBacklog").GetBoolean());
    }

    [Fact]
    public async Task Leave_someone_elses_backlog_alone_when_a_review_asks_to_leave_the_backlog()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var mine = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        using var theirs = Client(connectionString, SomeoneElse);
        (await theirs.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh))).EnsureSuccessStatusCode();

        (await mine.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh, removeFromBacklog: true)))
            .EnsureSuccessStatusCode();

        Assert.Single(await theirs.ListBacklogAsync());
    }

    /// <summary>
    /// The denormalisation ADR-0002 rests on: what the catalogue said at search
    /// time is now this application's own, and a later read never asks again.
    /// </summary>
    [Fact]
    public async Task Store_the_picked_candidate_as_a_project_of_our_own()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        var created = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));

        created.EnsureSuccessStatusCode();
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var project = (await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{id}")).GetProperty("project");
        Assert.Equal(Fresh.MusicBrainzId, project.GetProperty("musicBrainzId").GetGuid());
        Assert.Equal(Fresh.Artist, project.GetProperty("artist").GetString());
        Assert.Equal(Fresh.Title, project.GetProperty("title").GetString());
        Assert.Equal(Fresh.PrimaryType, project.GetProperty("type").GetString());
        Assert.Equal(Fresh.FirstReleaseDate, project.GetProperty("firstReleaseDate").GetString());
        Assert.Equal(
            Fresh.Genres,
            project.GetProperty("genres").EnumerateArray().Select(genre => genre.GetString()!).ToArray());
    }

    /// <summary>
    /// A Project is identified by its MusicBrainz identifier (ADR-0001), so the
    /// second person to review the same candidate reviews the same Project row.
    /// </summary>
    [Fact]
    public async Task Reuse_the_project_when_the_candidate_has_been_reviewed_before()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var mine = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        using var theirs = Client(connectionString, SomeoneElse);

        var first = await mine.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));
        var second = await theirs.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));

        first.EnsureSuccessStatusCode();
        second.EnsureSuccessStatusCode();

        Assert.Equal(await ProjectIdOf(first), await ProjectIdOf(second));
    }

    /// <summary>
    /// Cover art is fetched once, when the Project is first saved, so no read
    /// ever waits on the archive.
    /// </summary>
    [Fact]
    public async Task Store_the_cover_art_the_archive_had_when_the_project_was_saved()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        var art = new FakeCoverArtSource
        {
            Art = { [Fresh.MusicBrainzId] = "https://coverartarchive.example/front-250.jpg" },
        };
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId, coverArt: art);

        var created = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));

        created.EnsureSuccessStatusCode();
        var project = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("project");
        Assert.Equal(
            "https://coverartarchive.example/front-250.jpg",
            project.GetProperty("coverArtUrl").GetString());
    }

    [Fact]
    public async Task Save_a_review_of_a_project_the_archive_has_no_art_for()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        var created = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var project = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("project");
        Assert.Equal(JsonValueKind.Null, project.GetProperty("coverArtUrl").ValueKind);
    }

    /// <summary>
    /// Artwork is decoration. Its service failing must cost a grey tile, never
    /// the Review the reviewer just wrote. ADR-0009.
    /// </summary>
    [Fact]
    public async Task Save_a_review_while_the_cover_art_service_is_failing()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(
            connectionString,
            AmbrosiaApiFactory.DefaultClerkUserId,
            coverArt: new FakeCoverArtSource { Failing = true });

        var created = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var project = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("project");
        Assert.Equal(JsonValueKind.Null, project.GetProperty("coverArtUrl").ValueKind);
    }

    [Fact]
    public async Task Show_a_created_review_in_the_list_straight_away()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));

        var reviews = await client.ListReviewsAsync();
        Assert.Single(reviews!);
    }

    [Fact]
    public async Task Refuse_a_second_review_of_a_project_and_name_the_first()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        var alreadyReviewed = Seeded.Reviews[0];

        var response = await client.PostAsJsonAsync(
            "/api/reviews", NewReview.Of(FakeCatalog.FixtureCandidates[0]));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var conflict = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(alreadyReviewed.Id, conflict.GetProperty("existingReviewId").GetGuid());
    }

    [Fact]
    public async Task Let_two_different_users_review_the_same_project()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var someoneElse = Client(connectionString, SomeoneElse);

        var response = await someoneElse.PostAsJsonAsync(
            "/api/reviews", NewReview.Of(FakeCatalog.FixtureCandidates[0]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var theirs = await someoneElse.ListReviewsAsync();
        Assert.Single(theirs!);

        using var mine = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        var ours = await mine.ListReviewsAsync();
        Assert.Equal(Seeded.Reviews.Count, ours!.Length);
    }

    [Fact]
    public async Task Ignore_a_user_identifier_sent_by_the_client()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        var response = await client.PostAsJsonAsync("/api/reviews", new
        {
            userId = SomeoneElse,
            project = NewReview.Project(Fresh),
            rating = 5,
            dateReviewed = "2026-03-04",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        // It landed on the configured user, not the one the client asked for.
        var reviews = await client.ListReviewsAsync();
        Assert.Single(reviews!);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task Reject_a_rating_outside_one_to_ten_and_persist_nothing(int rating)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        var response = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh, rating));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var reviews = await client.ListReviewsAsync();
        Assert.Empty(reviews!);
    }

    /// <summary>
    /// ADR-0001: a work the catalogue does not know about cannot be a Project,
    /// so there is no way to review one by typing its metadata.
    /// </summary>
    [Fact]
    public async Task Refuse_a_review_of_a_project_with_no_musicbrainz_identifier()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        var response = await client.PostAsJsonAsync("/api/reviews", new
        {
            project = new { musicBrainzId = Guid.Empty, artist = "Someone", title = "Something" },
            rating = 5,
            dateReviewed = "2026-03-04",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var reviews = await client.ListReviewsAsync();
        Assert.Empty(reviews!);
    }

    private static async Task<Guid> ProjectIdOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("project").GetProperty("id").GetGuid();

    private HttpClient Client(
        string connectionString,
        string userId,
        IProjectCatalog? catalog = null,
        ICoverArtSource? coverArt = null,
        TimeProvider? time = null)
    {
        var factory = new AmbrosiaApiFactory(connectionString, catalog, coverArt, time);
        _factories.Add(factory);
        return factory.CreateClientFor(userId);
    }

    public void Dispose()
    {
        foreach (var factory in _factories)
        {
            factory.Dispose();
        }
    }
}
