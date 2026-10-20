using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Models;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

/// <summary>
/// What the Backlog's Artist, Type, Genre and Recommender chips offer: every
/// value across the whole Backlog, not the page or the filtered view on screen.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class BacklogPickerValuesTests(PostgresFixture postgres) : IDisposable
{
    private const string SomeoneElse = "user_test_someone_else";

    private readonly List<AmbrosiaApiFactory> _factories = [];

    // Reviews are not the Backlog, so the seeded Reviews offer nothing here.
    [Fact]
    public async Task Offer_nothing_while_the_backlog_is_empty()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        var values = await client.GetFromJsonAsync<JsonElement>("/api/backlog/picker-values");

        Assert.Empty(Strings(values, "artists"));
        Assert.Empty(Strings(values, "types"));
        Assert.Empty(Strings(values, "genres"));
        Assert.Empty(Strings(values, "recommenders"));
    }

    // "none" is the picker's own option, so an empty recommender isn't a value.
    [Fact]
    public async Task Offer_each_value_once_in_alphabetical_order()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        await Backlog(client, Candidate("Radiohead", "OK Computer", "art rock", "alternative rock"), "bob");
        await Backlog(client, Candidate("Nas", "Illmatic", "hip hop"), "Bob");
        await Backlog(client, Candidate("Nas", "Stillmatic", "hip hop", "East Coast hip hop"), "");
        await Backlog(client, Candidate("The Beatles", "Abbey Road"), "bob");

        var values = await client.GetFromJsonAsync<JsonElement>("/api/backlog/picker-values");

        Assert.Equal(["Nas", "Radiohead", "The Beatles"], Strings(values, "artists"));
        Assert.Equal(["alternative rock", "art rock", "East Coast hip hop", "hip hop"], Strings(values, "genres"));
        Assert.Equal(["Bob", "bob"], Strings(values, "recommenders"));
    }

    // Each as a row shows it: an album classified mixtape is a Mixtape, not an
    // Album, and a Project with no type offers nothing to pick.
    [Fact]
    public async Task Offer_each_type_once_as_a_reviewer_sees_it()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        await Backlog(client, Candidate("Chance the Rapper", "Acid Rap") with { SecondaryTypes = ["Mixtape/Street"] }, "");
        await Backlog(client, Candidate("Radiohead", "My Iron Lung") with { PrimaryType = "EP" }, "");
        await Backlog(client, Candidate("Nas", "Illmatic"), "");
        await Backlog(client, Candidate("Nas", "Untitled") with { PrimaryType = null }, "");
        await Backlog(client, Candidate("Lil Nas X", "7") with { PrimaryType = "EP" }, "");

        var values = await client.GetFromJsonAsync<JsonElement>("/api/backlog/picker-values");

        Assert.Equal(["Album", "EP", "Mixtape"], Strings(values, "types"));
    }

    [Fact]
    public async Task Offer_only_the_users_own_values()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var someoneElse = Client(connectionString, SomeoneElse);
        await Backlog(someoneElse, Candidate("Portishead", "Dummy", "trip hop") with { PrimaryType = "Single" }, "Their sister");

        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        await Backlog(client, Candidate("Nas", "Illmatic", "hip hop"), "A friend");
        var values = await client.GetFromJsonAsync<JsonElement>("/api/backlog/picker-values");

        Assert.Equal(["Nas"], Strings(values, "artists"));
        Assert.Equal(["Album"], Strings(values, "types"));
        Assert.Equal(["hip hop"], Strings(values, "genres"));
        Assert.Equal(["A friend"], Strings(values, "recommenders"));
        Assert.Equal(["Portishead"], Strings(
            await someoneElse.GetFromJsonAsync<JsonElement>("/api/backlog/picker-values"), "artists"));
    }

    // A Review is not a Backlog Entry: its artist and recommender belong to the
    // Reviews list's chips.
    [Fact]
    public async Task Offer_nothing_that_is_only_reviewed()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        (await client.PostAsJsonAsync("/api/reviews", NewReview.Of(Candidate("Arca", "Xen", "electronic"), recommender: "My sister")))
            .EnsureSuccessStatusCode();
        await Backlog(client, Candidate("Nas", "Illmatic", "hip hop"), "A friend");

        var values = await client.GetFromJsonAsync<JsonElement>("/api/backlog/picker-values");

        Assert.Equal(["Nas"], Strings(values, "artists"));
        Assert.Equal(["hip hop"], Strings(values, "genres"));
        Assert.Equal(["A friend"], Strings(values, "recommenders"));
    }

    // The chips' options never depend on what the list is narrowed to.
    [Fact]
    public async Task Ignore_any_list_parameters()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        await Backlog(client, Candidate("Nas", "Illmatic", "hip hop"), "");
        await Backlog(client, Candidate("Radiohead", "OK Computer", "art rock"), "");

        var values = await client.GetFromJsonAsync<JsonElement>("/api/backlog/picker-values?artist=Nas");

        Assert.Equal(["Nas", "Radiohead"], Strings(values, "artists"));
    }

    private static string[] Strings(JsonElement values, string property) =>
        [.. values.GetProperty(property).EnumerateArray().Select(value => value.GetString()!)];

    private static ProjectCandidate Candidate(string artist, string title, params string[] genres) => new()
    {
        MusicBrainzId = Guid.NewGuid(),
        Artist = artist,
        Title = title,
        PrimaryType = "Album",
        Genres = genres,
    };

    private static async Task Backlog(HttpClient client, ProjectCandidate candidate, string recommender) =>
        (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(candidate, recommender)))
        .EnsureSuccessStatusCode();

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
