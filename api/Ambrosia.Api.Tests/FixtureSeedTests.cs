using Ambrosia.Api.Data;
using Ambrosia.Api.Startup;
using Ambrosia.Api.Tests.Harness;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class FixtureSeedTests(PostgresFixture postgres)
{
    private const string Owner = "user_test_seed_owner";

    [Fact]
    public async Task Seed_every_fixture_and_stay_idempotent()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();

        Assert.Equal(0, await SeedAsync(connectionString));
        Assert.Equal(0, await SeedAsync(connectionString));

        Assert.Equal(FixtureData.Projects.Count, await RowCountAsync(connectionString, "projects"));
        Assert.Equal(Seeded.Reviews.Count, await RowCountAsync(connectionString, "reviews"));
        Assert.Equal(1, await RowCountAsync(connectionString, $"users WHERE clerk_user_id = '{Owner}'"));
    }

    [Fact]
    public async Task Make_the_fixtures_visible_to_the_named_User_when_they_sign_in()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();

        Assert.Equal(0, await SeedAsync(connectionString));

        await using var factory = new AmbrosiaApiFactory(connectionString);
        using var owner = factory.CreateClientFor(Owner);
        using var someoneElse = factory.CreateClientFor("user_test_someone_else");
        Assert.Equal(Seeded.Reviews.Count, (await owner.ListReviewsAsync()).Length);
        Assert.Empty(await someoneElse.ListReviewsAsync());
    }

    /// <summary>
    /// A User already bound to the Clerk ID is the one seeded into, so seeding
    /// a staging owner's library never makes them a second, empty User.
    /// </summary>
    [Fact]
    public async Task Seed_into_the_User_already_bound_to_the_Clerk_ID()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        var existing = Guid.NewGuid();
        await ExecuteAsync(
            connectionString,
            $"INSERT INTO users (id, clerk_user_id, created_at) VALUES ('{existing}', '{Owner}', '2026-01-01T00:00:00Z');");

        Assert.Equal(0, await SeedAsync(connectionString));

        Assert.Equal(1, await RowCountAsync(connectionString, "users"));
        Assert.Equal(Seeded.Reviews.Count, await RowCountAsync(connectionString, $"reviews WHERE user_id = '{existing}'"));
    }

    /// <summary>
    /// Seeding makes the owner exactly as a first sign-in would, dated by the
    /// same clock, so the two can never disagree about what a new User is.
    /// </summary>
    [Fact]
    public async Task Date_a_User_it_makes_by_the_clock_it_is_given()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        var now = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

        Assert.Equal(0, await SeedAsync(connectionString, new FixedClock(now)));

        Assert.Equal(1, await RowCountAsync(
            connectionString, $"users WHERE clerk_user_id = '{Owner}' AND created_at = '{now:O}'"));
    }

    [Fact]
    public async Task Leave_a_fixture_Review_the_reviewer_replaced_alone()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        var fixture = Seeded.Reviews[0];
        // Deleted outright, so it must come back: the replaced row is skipped,
        // not the whole run.
        var deleted = Seeded.Reviews[1];
        var replacement = Guid.NewGuid();

        Assert.Equal(0, await SeedAsync(connectionString));
        await ExecuteAsync(
            connectionString,
            $"""
            DELETE FROM reviews WHERE id IN ('{fixture.Id}', '{deleted.Id}');
            INSERT INTO reviews (id, user_id, project_id, rating, notes, highlights, recommender, date_reviewed, owned_physically)
            SELECT '{replacement}', id, '{fixture.ProjectId}', 2, '', '', '', '2026-02-01', false
            FROM users WHERE clerk_user_id = '{Owner}';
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

    private static Task<int> SeedAsync(string connectionString, TimeProvider? time = null) =>
        FixtureSeedEntrypoint.RunAsync(
            connectionString, NullLogger.Instance, Owner, time ?? TimeProvider.System, CancellationToken.None);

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
