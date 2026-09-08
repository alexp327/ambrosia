using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Data;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

/// <summary>
/// The promise ADR-0002 is built on, asserted rather than assumed: an outage in
/// somebody else's service takes search away and nothing else. Every request
/// here runs against a catalogue that fails every call.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class CatalogOutageTests(PostgresFixture postgres) : IDisposable
{
    private static readonly Guid UserId = Guid.Parse(AmbrosiaApiFactory.DefaultUserId);

    private readonly List<AmbrosiaApiFactory> _factories = [];

    [Fact]
    public async Task Read_every_review_while_the_catalogue_is_down()
    {
        using var client = await ClientAsync();

        var reviews = await client.GetFromJsonAsync<JsonElement[]>("/api/reviews");

        Assert.Equal(FixtureData.ReviewsFor(UserId).Count, reviews!.Length);
        // Served from this application's own row, which is what makes it work:
        // the metadata was copied at save time and is never re-fetched.
        Assert.Equal(
            FixtureData.Projects[0].Title,
            reviews[0].GetProperty("project").GetProperty("title").GetString());
    }

    [Fact]
    public async Task Read_one_review_while_the_catalogue_is_down()
    {
        using var client = await ClientAsync();

        var response = await client.GetAsync($"/api/reviews/{FixtureData.ReviewsFor(UserId)[0].Id}");

        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Edit_a_review_while_the_catalogue_is_down()
    {
        using var client = await ClientAsync();
        var id = FixtureData.ReviewsFor(UserId)[0].Id;

        var response = await client.PatchAsJsonAsync($"/api/reviews/{id}", new { rating = 4 });

        response.EnsureSuccessStatusCode();

        var review = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{id}");
        Assert.Equal(4, review.GetProperty("rating").GetInt32());
    }

    [Fact]
    public async Task Delete_a_review_while_the_catalogue_is_down()
    {
        using var client = await ClientAsync();

        var response = await client.DeleteAsync($"/api/reviews/{FixtureData.ReviewsFor(UserId)[0].Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<HttpClient> ClientAsync()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        var factory = new AmbrosiaApiFactory(
            connectionString,
            AmbrosiaApiFactory.DefaultUserId,
            new FakeCatalog { Failing = true },
            new FakeCoverArtSource { Failing = true });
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
