using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class StartupConfigurationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task The_api_fails_fast_when_the_user_uuid_is_absent()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        await using var factory = new AmbrosiaApiFactory(connectionString, userId: null);

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("Ambrosia:UserId", error.Message);
    }

    [Fact]
    public async Task The_api_fails_fast_when_the_user_uuid_is_unparseable()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        await using var factory = new AmbrosiaApiFactory(connectionString, userId: "not-a-uuid");

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("must be a UUID", error.Message);
    }

    [Fact]
    public void The_api_fails_fast_when_the_connection_string_is_absent()
    {
        using var factory = new AmbrosiaApiFactory(connectionString: null, AmbrosiaApiFactory.DefaultUserId);

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("Ambrosia", error.Message);
    }
}
