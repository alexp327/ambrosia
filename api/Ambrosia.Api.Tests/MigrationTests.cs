using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Data;
using Ambrosia.Api.Startup;
using Ambrosia.Api.Tests.Harness;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class MigrationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Apply_cleanly_to_an_empty_database()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        var exitCode = await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance);

        Assert.Equal(0, exitCode);
        Assert.True(await TableExistsAsync(connectionString, "placeholders"));
    }

    [Fact]
    public async Task Are_idempotent_when_run_twice()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));
        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));
    }

    [Fact]
    public async Task Report_a_non_zero_exit_code_when_they_fail()
    {
        var unreachable = "Host=127.0.0.1;Port=1;Database=nope;Username=nope;Password=nope;Timeout=2";

        Assert.Equal(1, await MigratorEntrypoint.RunAsync(unreachable, NullLogger.Instance));
    }

    [Fact]
    public async Task The_api_refuses_to_start_against_an_unmigrated_database()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("pending migration", error.Message);
    }

    [Fact]
    public async Task Seed_fixture_data_when_asked_and_stay_idempotent()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance, seedFixtures: true));
        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance, seedFixtures: true));

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        var placeholders = await client.GetFromJsonAsync<JsonElement[]>("/api/placeholders");

        Assert.Equal(FixtureData.Placeholders.Count, placeholders!.Length);
        Assert.Equal("Fixture: first placeholder", placeholders[0].GetProperty("label").GetString());
    }

    [Fact]
    public async Task Leave_the_database_empty_when_fixtures_are_not_asked_for()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));

        await using var factory = new AmbrosiaApiFactory(connectionString, AmbrosiaApiFactory.DefaultUserId);
        using var client = factory.CreateClient();

        Assert.Equal("[]", await client.GetStringAsync("/api/placeholders"));
    }

    private static async Task<bool> TableExistsAsync(string connectionString, string table)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT to_regclass(@table) IS NOT NULL", connection);
        command.Parameters.AddWithValue("table", table);
        return (bool)(await command.ExecuteScalarAsync())!;
    }
}
