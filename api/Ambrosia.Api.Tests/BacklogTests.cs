using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Models;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

/// <summary>
/// The Backlog, through its HTTP surface. Projects are put in place the way a
/// reviewer puts them there — by adding a picked candidate, or reviewing one —
/// rather than by writing rows. ADR-0005.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class BacklogTests(PostgresFixture postgres) : IDisposable
{
    /// <summary>The candidate no fixture Project exists for, so adding it creates one.</summary>
    private static readonly ProjectCandidate Fresh = FakeCatalog.Unreviewed;

    private readonly List<AmbrosiaApiFactory> _factories = [];

    /// <summary>
    /// A candidate nobody has reviewed becomes a Project at the moment it is
    /// backlogged, its facts copied across then. ADR-0012.
    /// </summary>
    [Fact]
    public async Task Adding_a_new_candidate_creates_its_project_and_the_entry()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        var art = new FakeCoverArtSource
        {
            Art = { [Fresh.MusicBrainzId] = "https://coverartarchive.example/front-250.jpg" },
        };
        using var client = Client(connectionString, coverArt: art);

        var added = await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh, "A friend"));

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var entry = Assert.Single(await BacklogAsync(client));
        Assert.Equal("A friend", entry.GetProperty("recommender").GetString());
        var project = entry.GetProperty("project");
        Assert.Equal(Fresh.MusicBrainzId, project.GetProperty("musicBrainzId").GetGuid());
        Assert.Equal(Fresh.Artist, project.GetProperty("artist").GetString());
        Assert.Equal(Fresh.Title, project.GetProperty("title").GetString());
        Assert.Equal(Fresh.PrimaryType, project.GetProperty("type").GetString());
        Assert.Equal(Fresh.FirstReleaseDate, project.GetProperty("firstReleaseDate").GetString());
        Assert.Equal(
            "https://coverartarchive.example/front-250.jpg",
            project.GetProperty("coverArtUrl").GetString());
    }

    /// <summary>The server dates an entry; a client has no say in when it was added.</summary>
    [Fact]
    public async Task An_entry_is_dated_when_it_is_added()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var before = DateTimeOffset.UtcNow;

        var added = await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh));

        added.EnsureSuccessStatusCode();
        var dateAdded = (await added.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("dateAdded").GetDateTimeOffset();
        Assert.InRange(dateAdded, before.AddSeconds(-1), DateTimeOffset.UtcNow.AddSeconds(1));
    }

    [Fact]
    public async Task An_entry_without_a_recommender_has_none()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);

        var added = await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh));

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var entry = Assert.Single(await BacklogAsync(client));
        Assert.Equal(string.Empty, entry.GetProperty("recommender").GetString());
    }

    /// <summary>
    /// Marking a reviewed Project for a Redux Review is adding it to the
    /// Backlog, and it is the Project the Review already has. ADR-0012.
    /// </summary>
    [Fact]
    public async Task Adding_a_reviewed_project_reuses_it()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        var reviewed = await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Fresh));
        reviewed.EnsureSuccessStatusCode();
        var projectId = (await reviewed.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("project").GetProperty("id").GetGuid();

        var added = await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh));

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var entry = Assert.Single(await BacklogAsync(client));
        Assert.Equal(projectId, entry.GetProperty("project").GetProperty("id").GetGuid());
    }

    /// <summary>
    /// One Project per MBID (ADR-0001): a second person backlogging the same
    /// candidate shares the row the first one stored.
    /// </summary>
    [Fact]
    public async Task Adding_a_stored_but_unreviewed_project_reuses_it()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var mine = Client(connectionString);
        using var theirs = Client(connectionString, "7c9e4a11-0000-4000-8000-000000000abc");

        var first = await theirs.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh));
        var second = await mine.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(await ProjectIdOf(first), await ProjectIdOf(second));
        Assert.Single(await BacklogAsync(mine));
    }

    [Fact]
    public async Task Adding_a_project_already_in_the_backlog_is_a_conflict()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh))).EnsureSuccessStatusCode();

        var again = await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh, "Someone else"));

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var entry = Assert.Single(await BacklogAsync(client));
        Assert.Equal(string.Empty, entry.GetProperty("recommender").GetString());
    }

    /// <summary>ADR-0001: a work the catalogue does not know cannot be a Project.</summary>
    [Fact]
    public async Task A_candidate_with_no_musicbrainz_identifier_is_rejected()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);

        var added = await client.PostAsJsonAsync("/api/backlog", new
        {
            project = new { musicBrainzId = Guid.Empty, artist = "Someone", title = "Something" },
        });

        Assert.Equal(HttpStatusCode.BadRequest, added.StatusCode);
        Assert.Empty(await BacklogAsync(client));
    }

    [Fact]
    public async Task A_recommender_longer_than_two_hundred_characters_is_rejected()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);

        var added = await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh, new string('x', 201)));

        Assert.Equal(HttpStatusCode.BadRequest, added.StatusCode);
        Assert.Empty(await BacklogAsync(client));
    }

    [Fact]
    public async Task The_backlog_lists_the_longest_waiting_first()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString);
        ProjectCandidate[] inOrderAdded = [Fresh, FakeCatalog.FixtureCandidates[2], FakeCatalog.FixtureCandidates[0]];

        foreach (var candidate in inOrderAdded)
        {
            (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(candidate))).EnsureSuccessStatusCode();
        }

        Assert.Equal(
            inOrderAdded.Select(candidate => candidate.MusicBrainzId),
            (await BacklogAsync(client)).Select(entry =>
                entry.GetProperty("project").GetProperty("musicBrainzId").GetGuid()));
    }

    [Fact]
    public async Task The_backlog_holds_only_the_configured_users_entries()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var mine = Client(connectionString);
        using var theirs = Client(connectionString, "7c9e4a11-0000-4000-8000-000000000abc");

        (await theirs.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Fresh))).EnsureSuccessStatusCode();

        Assert.Empty(await BacklogAsync(mine));
    }

    private static async Task<JsonElement[]> BacklogAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement[]>("/api/backlog"))!;

    private static async Task<Guid> ProjectIdOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("project").GetProperty("id").GetGuid();

    private HttpClient Client(
        string connectionString,
        string? userId = null,
        ICoverArtSource? coverArt = null)
    {
        var factory = new AmbrosiaApiFactory(
            connectionString, userId ?? AmbrosiaApiFactory.DefaultUserId, coverArt: coverArt);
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
