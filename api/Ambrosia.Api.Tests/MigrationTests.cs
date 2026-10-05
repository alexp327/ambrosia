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
        Assert.True(await TableExistsAsync(connectionString, "projects"));
        Assert.True(await TableExistsAsync(connectionString, "reviews"));
    }

    [Fact]
    public async Task Are_idempotent_when_run_twice()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));
        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));
    }

    [Fact]
    public async Task Leave_no_trace_of_the_plumbing_placeholder()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();

        Assert.False(await TableExistsAsync(connectionString, "placeholders"));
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
    public async Task Seed_fixture_data_only_when_asked_and_stay_idempotent()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        var userId = Guid.Parse(AmbrosiaApiFactory.DefaultUserId);

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(
            connectionString, NullLogger.Instance, seedFixtures: true, fixtureUserId: userId));
        Assert.Equal(0, await MigratorEntrypoint.RunAsync(
            connectionString, NullLogger.Instance, seedFixtures: true, fixtureUserId: userId));

        Assert.Equal(FixtureData.Projects.Count, await RowCountAsync(connectionString, "projects"));
        Assert.Equal(FixtureData.ReviewsFor(userId).Count, await RowCountAsync(connectionString, "reviews"));
    }

    [Fact]
    public async Task Leave_a_fixture_Review_the_reviewer_replaced_alone()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        var userId = Guid.Parse(AmbrosiaApiFactory.DefaultUserId);
        var fixture = FixtureData.ReviewsFor(userId)[0];
        // Deleted outright, so it must come back: proves seeding ran rather than
        // failing on the replaced row and being logged and ignored.
        var deleted = FixtureData.ReviewsFor(userId)[1];
        var replacement = Guid.NewGuid();

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(
            connectionString, NullLogger.Instance, seedFixtures: true, fixtureUserId: userId));
        await ExecuteAsync(
            connectionString,
            $"""
            DELETE FROM reviews WHERE id IN ('{fixture.Id}', '{deleted.Id}');
            INSERT INTO reviews (id, user_id, project_id, rating, notes, highlights, recommender, date_reviewed, owns_vinyl, needs_redux_review)
            VALUES ('{replacement}', '{userId}', '{fixture.ProjectId}', 2, '', '', '', '2026-02-01', false, false);
            """);

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(
            connectionString, NullLogger.Instance, seedFixtures: true, fixtureUserId: userId));

        Assert.Equal(1, await RowCountAsync(connectionString, $"reviews WHERE project_id = '{fixture.ProjectId}'"));
        Assert.Equal(1, await RowCountAsync(connectionString, $"reviews WHERE id = '{replacement}'"));
        Assert.Equal(1, await RowCountAsync(connectionString, $"reviews WHERE id = '{deleted.Id}'"));
    }

    [Fact]
    public async Task Still_succeed_when_seeding_fixtures_fails()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        var userId = Guid.Parse(AmbrosiaApiFactory.DefaultUserId);
        var illmatic = FixtureData.Projects[0];

        // The reviewer catalogued the fixture's album before staging seeded it:
        // a different id for the same MBID, which the unique index refuses.
        await ExecuteAsync(
            connectionString,
            $$"""
            INSERT INTO projects (id, musicbrainz_id, artist, title, primary_type, secondary_types, first_release_date, genres)
            VALUES ('{{Guid.NewGuid()}}', '{{illmatic.MusicBrainzId}}', '{{illmatic.Artist}}', '{{illmatic.Title}}', 'Album', '{}', '1994', '{}');
            """);

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(
            connectionString, NullLogger.Instance, seedFixtures: true, fixtureUserId: userId));
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<int> RowCountAsync(string connectionString, string from)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT count(*) FROM {from}", connection);
        return (int)(long)(await command.ExecuteScalarAsync())!;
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
