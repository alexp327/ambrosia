using Ambrosia.Api.Data;
using Ambrosia.Api.Startup;
using Ambrosia.Api.Tests.Harness;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class FixtureSeedTests(PostgresFixture postgres)
{
    private static readonly Guid UserId = Guid.Parse(AmbrosiaApiFactory.DefaultUserId);

    [Fact]
    public async Task Seed_every_fixture_and_stay_idempotent()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();

        Assert.Equal(0, await SeedAsync(connectionString));
        Assert.Equal(0, await SeedAsync(connectionString));

        Assert.Equal(FixtureData.Projects.Count, await RowCountAsync(connectionString, "projects"));
        Assert.Equal(FixtureData.ReviewsFor(UserId).Count, await RowCountAsync(connectionString, "reviews"));
        Assert.Equal(1, await RowCountAsync(connectionString, $"users WHERE id = '{UserId}' AND clerk_user_id IS NULL"));
    }

    /// <summary>The configured User's row is theirs once it exists: seeding leaves it as found.</summary>
    [Fact]
    public async Task Leave_an_existing_User_alone()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await ExecuteAsync(
            connectionString,
            $"INSERT INTO users (id, clerk_user_id, created_at) VALUES ('{UserId}', 'user_2abc', '2026-01-01T00:00:00Z');");

        Assert.Equal(0, await SeedAsync(connectionString));

        Assert.Equal(1, await RowCountAsync(connectionString, $"users WHERE clerk_user_id = 'user_2abc'"));
        Assert.Equal(FixtureData.ReviewsFor(UserId).Count, await RowCountAsync(connectionString, "reviews"));
    }

    [Fact]
    public async Task Leave_a_fixture_Review_the_reviewer_replaced_alone()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        var fixture = FixtureData.ReviewsFor(UserId)[0];
        // Deleted outright, so it must come back: the replaced row is skipped,
        // not the whole run.
        var deleted = FixtureData.ReviewsFor(UserId)[1];
        var replacement = Guid.NewGuid();

        Assert.Equal(0, await SeedAsync(connectionString));
        await ExecuteAsync(
            connectionString,
            $"""
            DELETE FROM reviews WHERE id IN ('{fixture.Id}', '{deleted.Id}');
            INSERT INTO reviews (id, user_id, project_id, rating, notes, highlights, recommender, date_reviewed, owned_physically)
            VALUES ('{replacement}', '{UserId}', '{fixture.ProjectId}', 2, '', '', '', '2026-02-01', false);
            """);

        Assert.Equal(0, await SeedAsync(connectionString));

        Assert.Equal(1, await RowCountAsync(connectionString, $"reviews WHERE project_id = '{fixture.ProjectId}'"));
        Assert.Equal(1, await RowCountAsync(connectionString, $"reviews WHERE id = '{replacement}'"));
        Assert.Equal(1, await RowCountAsync(connectionString, $"reviews WHERE id = '{deleted.Id}'"));
    }

    [Fact]
    public async Task Report_a_non_zero_exit_code_when_seeding_fails()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        var illmatic = FixtureData.Projects[0];

        // The fixture's album catalogued before seeding ran: a different id for
        // the same MBID, which the unique index refuses.
        await ExecuteAsync(
            connectionString,
            $$"""
            INSERT INTO projects (id, musicbrainz_id, artist, title, primary_type, secondary_types, first_release_date, genres)
            VALUES ('{{Guid.NewGuid()}}', '{{illmatic.MusicBrainzId}}', '{{illmatic.Artist}}', '{{illmatic.Title}}', 'Album', '{}', '1994', '{}');
            """);

        Assert.Equal(1, await SeedAsync(connectionString));
    }

    private static Task<int> SeedAsync(string connectionString) =>
        FixtureSeedEntrypoint.RunAsync(connectionString, NullLogger.Instance, UserId);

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
}
