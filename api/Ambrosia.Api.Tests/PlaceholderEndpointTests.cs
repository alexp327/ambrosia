using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Data;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class PlaceholderEndpointTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Return_nothing_from_an_unseeded_database()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/placeholders");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Return_the_fixture_rows_when_the_database_was_seeded()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var placeholders = await client.GetFromJsonAsync<JsonElement[]>("/api/placeholders");

        Assert.Equal(FixtureData.Placeholders.Count, placeholders!.Length);
        Assert.Equal("Fixture: first placeholder", placeholders[0].GetProperty("label").GetString());
    }
}
