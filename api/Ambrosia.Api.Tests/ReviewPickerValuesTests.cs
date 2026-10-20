using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Models;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class ReviewPickerValuesTests(PostgresFixture postgres) : IDisposable
{
    private const string SomeoneElse = "user_test_someone_else";

    private readonly List<AmbrosiaApiFactory> _factories = [];

    [Fact]
    public async Task Offer_nothing_before_anything_is_reviewed()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        var values = await client.GetFromJsonAsync<JsonElement>("/api/reviews/picker-values");

        Assert.Empty(Strings(values, "artists"));
        Assert.Empty(Strings(values, "recommenders"));
        Assert.Empty(Strings(values, "types"));
    }

    // "none" is the picker's own option, so an empty recommender isn't a value.
    [Fact]
    public async Task Offer_each_artist_and_recommender_once_in_alphabetical_order()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        await Save(client, Candidate("Radiohead", "OK Computer"), "new release");

        var values = await client.GetFromJsonAsync<JsonElement>("/api/reviews/picker-values");

        Assert.Equal(["Chance the Rapper", "Nas", "Radiohead"], Strings(values, "artists"));
        Assert.Equal(["A friend", "new release"], Strings(values, "recommenders"));
    }

    [Fact]
    public async Task Offer_recommenders_exactly_as_they_were_typed()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        await Save(client, Candidate("dvsn", "Sept. 5th"), "bob");
        await Save(client, Candidate("The Beatles", "Abbey Road"), "Bob");
        await Save(client, Candidate("Arca", "Xen"), "Bob ");

        var values = await client.GetFromJsonAsync<JsonElement>("/api/reviews/picker-values");

        Assert.Equal(["Arca", "dvsn", "The Beatles"], Strings(values, "artists"));
        Assert.Equal(["Bob", "bob", "Bob "], Strings(values, "recommenders"));
    }

    // Each as a row shows it: an album classified mixtape is a Mixtape, not an
    // Album, and a Project with no type offers nothing to pick.
    [Fact]
    public async Task Offer_each_type_once_as_a_reviewer_sees_it()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        await Save(client, Candidate("Chance the Rapper", "Coloring Book") with { SecondaryTypes = ["Mixtape/Street"] }, "");
        await Save(client, Candidate("Lil Nas X", "7") with { PrimaryType = "EP" }, "");
        await Save(client, Candidate("Nas", "Illmatic"), "");
        await Save(client, Candidate("Nas", "Untitled") with { PrimaryType = null }, "");
        await Save(client, Candidate("Lil Nas X", "Panini") with { PrimaryType = "EP" }, "");

        var values = await client.GetFromJsonAsync<JsonElement>("/api/reviews/picker-values");

        Assert.Equal(["Album", "EP", "Mixtape"], Strings(values, "types"));
    }

    [Fact]
    public async Task Offer_only_the_users_own_values()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var someoneElse = Client(connectionString, SomeoneElse);
        await Save(someoneElse, Candidate("Portishead", "Dummy") with { PrimaryType = "Single" }, "Their sister");

        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        var values = await client.GetFromJsonAsync<JsonElement>("/api/reviews/picker-values");

        Assert.DoesNotContain("Portishead", Strings(values, "artists"));
        Assert.DoesNotContain("Their sister", Strings(values, "recommenders"));
        Assert.DoesNotContain("Single", Strings(values, "types"));
        Assert.Equal(["Portishead"], Strings(
            await someoneElse.GetFromJsonAsync<JsonElement>("/api/reviews/picker-values"), "artists"));
    }

    // Known when it was backlogged, often long before anything is reviewed.
    [Fact]
    public async Task Offer_recommenders_that_appear_only_in_the_backlog()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        await Save(client, Candidate("Nas", "Illmatic"), "A friend");
        (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Candidate("Arca", "Xen"), "My sister")))
            .EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(Candidate("dvsn", "Sept. 5th"), "A friend")))
            .EnsureSuccessStatusCode();

        var values = await client.GetFromJsonAsync<JsonElement>("/api/reviews/picker-values");

        Assert.Equal(["A friend", "My sister"], Strings(values, "recommenders"));
    }

    private static string[] Strings(JsonElement values, string property) =>
        [.. values.GetProperty(property).EnumerateArray().Select(value => value.GetString()!)];

    private static ProjectCandidate Candidate(string artist, string title) => new()
    {
        MusicBrainzId = Guid.NewGuid(),
        Artist = artist,
        Title = title,
        PrimaryType = "Album",
    };

    private static async Task Save(HttpClient client, ProjectCandidate candidate, string recommender) =>
        (await client.PostAsJsonAsync("/api/reviews", NewReview.Of(candidate, recommender: recommender)))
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
