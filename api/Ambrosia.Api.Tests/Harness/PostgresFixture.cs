using Ambrosia.Api.Startup;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// One throwaway Postgres container for the whole suite. Tests that need a
/// clean schema ask for their own database inside it rather than paying for
/// another container.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18-alpine").Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>
    /// Creates a database with the schema already applied, by running the real
    /// migrator. Most tests want this: an unmigrated database is a case the API
    /// deliberately refuses to serve.
    /// </summary>
    public async Task<string> CreateMigratedDatabaseAsync(bool seedFixtures = false)
    {
        var connectionString = await CreateDatabaseAsync();
        if (await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance) != 0)
        {
            throw new InvalidOperationException("Migrations failed while setting up a test database.");
        }

        if (seedFixtures && await FixtureSeedEntrypoint.RunAsync(
                connectionString,
                NullLogger.Instance,
                AmbrosiaApiFactory.DefaultClerkUserId,
                TimeProvider.System,
                CancellationToken.None) != 0)
        {
            throw new InvalidOperationException("Seeding fixtures failed while setting up a test database.");
        }

        return connectionString;
    }

    /// <summary>Creates an empty database and returns a connection string for it.</summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var name = $"ambrosia_{Guid.NewGuid():N}";

        await using (var connection = new NpgsqlConnection(_container.GetConnectionString()))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
            await command.ExecuteNonQueryAsync();
        }

        // Unpooled: every database is a pool of its own, used by one test, and
        // a pool's idle connections outlive it. Enough tests' worth of those
        // exhausts the container's connections.
        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = name, Pooling = false }
            .ConnectionString;
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
