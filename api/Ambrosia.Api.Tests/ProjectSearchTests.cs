using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Data;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

/// <summary>
/// The one screen that reads the catalogue. The catalogue itself is faked here
/// — continuous integration must never contact MusicBrainz (ADR-0009) — so what
/// is under test is what this application does with an answer, which is the only
/// part it owns.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class ProjectSearchTests(PostgresFixture postgres) : IDisposable
{
    private static readonly Guid UserId = Guid.Parse(AmbrosiaApiFactory.DefaultUserId);
    private const string SomeoneElse = "7c9e4a11-0000-4000-8000-000000000abc";

    private readonly List<AmbrosiaApiFactory> _factories = [];

    [Fact]
    public async Task Return_candidates_in_our_own_shape()
    {
        using var client = await ClientAsync();

        var candidates = await client.GetFromJsonAsync<JsonElement[]>("/api/projects/search?query=Portishead");

        var found = Assert.Single(candidates!);
        Assert.Equal(FakeCatalog.Unreviewed.MusicBrainzId, found.GetProperty("musicBrainzId").GetGuid());
        Assert.Equal("Portishead", found.GetProperty("artist").GetString());
        Assert.Equal("Dummy", found.GetProperty("title").GetString());
        Assert.Equal("Album", found.GetProperty("type").GetString());
        Assert.Equal("1994-08-22", found.GetProperty("firstReleaseDate").GetString());
        Assert.Equal(JsonValueKind.Null, found.GetProperty("existingReviewId").ValueKind);
    }

    /// <summary>
    /// Art lets a reviewer tell two similarly named releases apart, and it is
    /// offered without being looked up — so an artwork outage cannot slow or
    /// fail a search.
    /// </summary>
    [Fact]
    public async Task Offer_cover_art_even_while_the_archive_is_down()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        const string art = "https://art.example/dummy.jpg";
        using var client = Client(
            connectionString,
            AmbrosiaApiFactory.DefaultUserId,
            coverArt: new FakeCoverArtSource
            {
                Art = { [FakeCatalog.Unreviewed.MusicBrainzId] = art },
                Failing = true,
            });

        var candidates = await client.GetFromJsonAsync<JsonElement[]>("/api/projects/search?query=Portishead");

        var found = Assert.Single(candidates!);
        Assert.Equal(art, found.GetProperty("coverArtUrl").GetString());
    }

    [Fact]
    public async Task Offer_no_cover_art_where_there_is_none()
    {
        using var client = await ClientAsync();

        var candidates = await client.GetFromJsonAsync<JsonElement[]>("/api/projects/search?query=Portishead");

        var found = Assert.Single(candidates!);
        Assert.Equal(JsonValueKind.Null, found.GetProperty("coverArtUrl").ValueKind);
    }

    /// <summary>
    /// A reviewer has to be able to tell "nothing matched" from "still loading",
    /// so nothing matching is an ordinary empty answer.
    /// </summary>
    [Fact]
    public async Task Return_nothing_when_nothing_matched()
    {
        using var client = await ClientAsync();

        var response = await client.GetAsync("/api/projects/search?query=Nothing%20By%20This%20Name");

        response.EnsureSuccessStatusCode();
        Assert.Equal("[]", await response.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Reviewing something twice is refused later anyway, so the chooser says so
    /// while the reviewer can still change their mind — and names the Review to
    /// go to instead.
    /// </summary>
    [Fact]
    public async Task Name_the_review_this_reviewer_already_wrote()
    {
        using var client = await ClientAsync(seedFixtures: true);
        var alreadyReviewed = FixtureData.ReviewsFor(UserId)[0];

        var candidates = await client.GetFromJsonAsync<JsonElement[]>(
            $"/api/projects/search?query={Uri.EscapeDataString(FixtureData.Projects[0].Title)}");

        var found = Assert.Single(candidates!);
        Assert.Equal(alreadyReviewed.Id, found.GetProperty("existingReviewId").GetGuid());
    }

    [Fact]
    public async Task Do_not_name_a_review_that_belongs_to_somebody_else()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, SomeoneElse);

        var candidates = await client.GetFromJsonAsync<JsonElement[]>(
            $"/api/projects/search?query={Uri.EscapeDataString(FixtureData.Projects[0].Title)}");

        var found = Assert.Single(candidates!);
        Assert.Equal(JsonValueKind.Null, found.GetProperty("existingReviewId").ValueKind);
    }

    /// <summary>
    /// Search marks a backlogged result, and a Review written from it starts
    /// with what was noted when it was backlogged, without the browser reading
    /// the whole Backlog to find out.
    /// </summary>
    [Fact]
    public async Task Carry_the_backlog_entry_of_a_backlogged_project()
    {
        using var client = await ClientAsync();
        var added = await client.PostAsJsonAsync(
            "/api/backlog",
            NewBacklogEntry.Of(FakeCatalog.Unreviewed, "A friend", dateRecommended: "2025-12-25"));
        added.EnsureSuccessStatusCode();

        var candidates = await client.GetFromJsonAsync<JsonElement[]>("/api/projects/search?query=Portishead");

        var entry = Assert.Single(candidates!).GetProperty("backlogEntry");
        Assert.Equal("A friend", entry.GetProperty("recommender").GetString());
        Assert.Equal("2025-12-25", entry.GetProperty("dateRecommended").GetString());
    }

    [Fact]
    public async Task Carry_no_backlog_entry_for_a_project_not_backlogged()
    {
        using var client = await ClientAsync(seedFixtures: true);

        var candidates = await client.GetFromJsonAsync<JsonElement[]>(
            $"/api/projects/search?query={Uri.EscapeDataString(FixtureData.Projects[0].Title)}");

        var found = Assert.Single(candidates!);
        Assert.Equal(JsonValueKind.Null, found.GetProperty("backlogEntry").ValueKind);
    }

    /// <summary>A release-group nobody has stored yet can be in nobody's Backlog.</summary>
    [Fact]
    public async Task Carry_no_backlog_entry_for_an_unknown_release_group()
    {
        using var client = await ClientAsync();

        var candidates = await client.GetFromJsonAsync<JsonElement[]>("/api/projects/search?query=Portishead");

        var found = Assert.Single(candidates!);
        Assert.Equal(JsonValueKind.Null, found.GetProperty("backlogEntry").ValueKind);
    }

    [Fact]
    public async Task Do_not_carry_a_backlog_entry_that_belongs_to_somebody_else()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var theirs = Client(connectionString, SomeoneElse);
        var added = await theirs.PostAsJsonAsync(
            "/api/backlog", NewBacklogEntry.Of(FakeCatalog.Unreviewed, "Their friend"));
        added.EnsureSuccessStatusCode();
        using var mine = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var candidates = await mine.GetFromJsonAsync<JsonElement[]>("/api/projects/search?query=Portishead");

        var found = Assert.Single(candidates!);
        Assert.Equal(JsonValueKind.Null, found.GetProperty("backlogEntry").ValueKind);
    }

    /// <summary>
    /// A search failing is somebody else's outage, and the status says so: the
    /// screen can tell the reviewer to try again rather than that the app broke.
    /// ADR-0002.
    /// </summary>
    [Fact]
    public async Task Report_a_catalogue_outage_as_a_transient_failure_of_its_own()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(
            connectionString, AmbrosiaApiFactory.DefaultUserId, new FakeCatalog { Failing = true });

        var response = await client.GetAsync("/api/projects/search?query=Illmatic");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("try again", problem.GetProperty("detail").GetString()!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Refuse_an_empty_search()
    {
        using var client = await ClientAsync();

        var response = await client.GetAsync("/api/projects/search?query=");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<HttpClient> ClientAsync(bool seedFixtures = false)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures);
        return Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
    }

    private HttpClient Client(
        string connectionString,
        string userId,
        FakeCatalog? catalog = null,
        FakeCoverArtSource? coverArt = null)
    {
        var factory = new AmbrosiaApiFactory(connectionString, userId, catalog, coverArt);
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
