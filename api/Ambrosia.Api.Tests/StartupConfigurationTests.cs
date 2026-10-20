using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class StartupConfigurationTests(PostgresFixture postgres)
{
    /// <summary>
    /// Without an authority there is nobody to trust, and an API that started
    /// anyway would answer every request 401 with nothing in the logs to say why.
    /// </summary>
    [Fact]
    public async Task The_api_fails_fast_when_the_token_authority_is_absent()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        await using var factory = new AmbrosiaApiFactory(connectionString, authority: null);

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("Ambrosia:Auth:Authority", error.Message);
    }

    [Fact]
    public async Task The_api_fails_fast_when_the_token_authority_is_not_an_https_url()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        await using var factory = new AmbrosiaApiFactory(connectionString, authority: "wealthy-hare-35");

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("must be an https URL", error.Message);
    }

    [Fact]
    public void The_api_fails_fast_when_the_connection_string_is_absent()
    {
        using var factory = new AmbrosiaApiFactory(connectionString: null);

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("Ambrosia", error.Message);
    }
}
