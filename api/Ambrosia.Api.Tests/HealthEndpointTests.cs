using System.Net;
using Ambrosia.Api.Startup;
using Ambrosia.Api.Tests.Harness;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class HealthEndpointTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Answers_healthy_when_the_schema_is_up_to_date()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Serves_placeholders_over_http()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/placeholders");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await response.Content.ReadAsStringAsync());
    }
}
