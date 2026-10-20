using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Models;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

/// <summary>
/// Random and Roll again: one entry picked on the server from the whole
/// filtered Backlog, with the Backlog list's filters and search (ADR-0011).
/// Each test narrows to one candidate, so where the pick lands is certain.
///
/// <list type="table">
/// <item>Dummy: Portishead, Album, by Mom.</item>
/// <item>My Iron Lung: Radiohead, EP, by nobody. Priority.</item>
/// <item>Illmatic: Nas, Album, by bob.</item>
/// <item>Acid Rap: Chance the Rapper, Mixtape, by A friend. Priority.</item>
/// </list>
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class BacklogRandomTests(PostgresFixture postgres) : IDisposable
{
    private static readonly ProjectCandidate Illmatic = FakeCatalog.FixtureCandidates[0];
    private static readonly ProjectCandidate AcidRap = FakeCatalog.FixtureCandidates[1];
    private static readonly ProjectCandidate MyIronLung = FakeCatalog.FixtureCandidates[2];
    private static readonly ProjectCandidate Dummy = FakeCatalog.Unreviewed;

    private readonly List<AmbrosiaApiFactory> _factories = [];

    private readonly Dictionary<string, string> _projectIds = [];

    private string? _connectionString;

    [Theory]
    [InlineData("type=Mixtape", "Acid Rap")]
    [InlineData("artist=Nas", "Illmatic")]
    [InlineData("recommender=", "My Iron Lung")]
    [InlineData("type=Album&recommender=Mom", "Dummy")]
    [InlineData("q=nas", "Illmatic")]
    [InlineData("priority=yes&type=EP", "My Iron Lung")]
    public async Task Pick_from_what_the_filters_leave(string query, string title)
    {
        using var client = await BacklogAsync();

        Assert.Equal(title, await PickedTitleAsync(client, query));
    }

    /// <summary>The only entry in the Backlog is the one picked, unfiltered.</summary>
    [Fact]
    public async Task Pick_from_the_whole_backlog_with_no_parameters()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(_connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Dummy))).EnsureSuccessStatusCode();

        Assert.Equal("Dummy", await PickedTitleAsync(client, ""));
    }

    /// <summary>Roll again never lands on the entry already on screen.</summary>
    [Fact]
    public async Task Never_pick_the_entry_it_excepts()
    {
        using var client = await BacklogAsync();

        Assert.Equal(
            "My Iron Lung",
            await PickedTitleAsync(client, $"artist=Nas,Radiohead&except={_projectIds["Illmatic"]}"));
        Assert.Equal(
            "Illmatic",
            await PickedTitleAsync(client, $"artist=Nas,Radiohead&except={_projectIds["My Iron Lung"]}"));
    }

    [Theory]
    [InlineData("title=nothing like it")]
    [InlineData("type=Single")]
    [InlineData("q=tyler")]
    public async Task Say_so_when_nothing_matches(string query)
    {
        using var client = await BacklogAsync();

        await AssertNothingToPickAsync(client, query);
    }

    /// <summary>Rolling again on the only entry the filters leave has nowhere to go.</summary>
    [Fact]
    public async Task Say_so_when_the_only_match_is_excepted()
    {
        using var client = await BacklogAsync();

        await AssertNothingToPickAsync(client, $"artist=Nas&except={_projectIds["Illmatic"]}");
    }

    [Fact]
    public async Task Say_so_when_the_backlog_is_empty()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(_connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        await AssertNothingToPickAsync(client, "");
    }

    /// <summary>
    /// The list's filters and search only: a sort or a page means nothing to a
    /// pick, and saying one is a caller's mistake rather than something to drop.
    /// </summary>
    [Theory]
    [InlineData("rating=9", "rating")]
    [InlineData("reviewed=maybe", "reviewed")]
    [InlineData("q=", "q")]
    [InlineData("sort=title", "sort")]
    [InlineData("page=1", "page")]
    [InlineData("size=25", "size")]
    [InlineData("except=", "except")]
    [InlineData("except=Illmatic", "except")]
    [InlineData("except=3f1c1c0e-9d3a-4a5f-9a0f-9c3f5b1c2d44&except=3f1c1c0e-9d3a-4a5f-9a0f-9c3f5b1c2d45", "except")]
    public async Task Reject_a_parameter_it_does_not_understand(string query, string parameter)
    {
        using var client = await BacklogAsync();

        var response = await client.GetAsync($"/api/backlog/random?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(parameter, out _));
    }

    /// <summary>
    /// Someone else's entry is never a candidate, though its Project is in
    /// this reviewer's Backlog too or matches the filters on its own.
    /// </summary>
    [Fact]
    public async Task Pick_only_from_the_users_own_backlog()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(_connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        using var someoneElse = Client(_connectionString, "user_test_someone_else");
        (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Illmatic))).EnsureSuccessStatusCode();
        foreach (var candidate in new[] { Dummy, Illmatic })
        {
            (await someoneElse.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(candidate)))
                .EnsureSuccessStatusCode();
        }

        await AssertNothingToPickAsync(client, "artist=Portishead");
        Assert.Equal("Illmatic", await PickedTitleAsync(client, ""));
    }

    /// <summary>The pick is the entry as its own page reads it.</summary>
    [Fact]
    public async Task Answer_with_the_entry()
    {
        using var client = await BacklogAsync();

        var picked = await client.GetFromJsonAsync<JsonElement>("/api/backlog/random?artist=Portishead");

        Assert.Equal(_projectIds["Dummy"], picked.GetProperty("project").GetProperty("id").GetString());
        Assert.Equal("Mom", picked.GetProperty("recommender").GetString());
    }

    private async Task<HttpClient> BacklogAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        var client = Client(_connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        (ProjectCandidate Candidate, string? Recommender, bool Priority)[] added =
        [
            (Dummy, "Mom", false),
            (MyIronLung, null, true),
            (Illmatic, "bob", false),
            (AcidRap, "A friend", true),
        ];

        foreach (var (candidate, recommender, priority) in added)
        {
            var response = await client.PostAsJsonAsync(
                "/api/backlog", NewBacklogEntry.Of(candidate, recommender, priority));
            response.EnsureSuccessStatusCode();
            var entry = await response.Content.ReadFromJsonAsync<JsonElement>();
            _projectIds[candidate.Title] = entry.GetProperty("project").GetProperty("id").GetString()!;
        }

        return client;
    }

    private static async Task<string> PickedTitleAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync(query == "" ? "/api/backlog/random" : $"/api/backlog/random?{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entry = await response.Content.ReadFromJsonAsync<JsonElement>();

        return entry.GetProperty("project").GetProperty("title").GetString()!;
    }

    private static async Task AssertNothingToPickAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync(query == "" ? "/api/backlog/random" : $"/api/backlog/random?{query}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private HttpClient Client(string connectionString, string userId)
    {
        var factory = new AmbrosiaApiFactory(connectionString);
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
