using Ambrosia.Api.Data;
using Ambrosia.Api.Startup;
using Ambrosia.Api.Tests.Harness;
using Microsoft.EntityFrameworkCore;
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
        Assert.True(await TableExistsAsync(connectionString, "backlog_entries"));
        Assert.True(await TableExistsAsync(connectionString, "users"));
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
    public async Task Migrate_without_seeding_any_rows()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));

        Assert.Equal(0, await RowCountAsync(connectionString, "projects"));
        Assert.Equal(0, await RowCountAsync(connectionString, "reviews"));
        Assert.Equal(0, await RowCountAsync(connectionString, "users"));
    }

    /// <summary>
    /// A column renamed under rows a reviewer already has: a rename that drops
    /// and re-adds would reset every Review to not owned.
    /// </summary>
    [Fact]
    public async Task Keep_whether_a_Review_is_owned_physically_across_the_rename()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using (var db = new AmbrosiaDbContext(
            new DbContextOptionsBuilder<AmbrosiaDbContext>().UseNpgsql(connectionString).Options))
        {
            await db.Database.MigrateAsync("20260901023347_CoreSchema");
        }

        var project = Guid.NewGuid();
        await ExecuteAsync(
            connectionString,
            $$"""
            INSERT INTO projects (id, musicbrainz_id, artist, title, primary_type, secondary_types, first_release_date, genres)
            VALUES ('{{project}}', '{{Guid.NewGuid()}}', 'Nas', 'Illmatic', 'Album', '{}', '1994', '{}');
            INSERT INTO reviews (id, user_id, project_id, rating, notes, highlights, recommender, date_reviewed, owns_vinyl, needs_redux_review)
            VALUES ('{{Guid.NewGuid()}}', '{{Guid.NewGuid()}}', '{{project}}', 9, '', '', '', '2026-01-01', true, false);
            """);

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));

        Assert.Equal(1, await RowCountAsync(connectionString, "reviews WHERE owned_physically"));
    }

    /// <summary>
    /// Marking for redux is a Backlog Entry now, and existing flags are not
    /// carried over: the column goes, Reviews and all. ADR-0012.
    /// </summary>
    [Fact]
    public async Task Drop_the_redux_flag_and_keep_the_Reviews()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using (var db = new AmbrosiaDbContext(
            new DbContextOptionsBuilder<AmbrosiaDbContext>().UseNpgsql(connectionString).Options))
        {
            await db.Database.MigrateAsync("20261010230238_AddBacklogEntries");
        }

        var project = Guid.NewGuid();
        await ExecuteAsync(
            connectionString,
            $$"""
            INSERT INTO projects (id, musicbrainz_id, artist, title, primary_type, secondary_types, first_release_date, genres)
            VALUES ('{{project}}', '{{Guid.NewGuid()}}', 'Nas', 'Illmatic', 'Album', '{}', '1994', '{}');
            INSERT INTO reviews (id, user_id, project_id, rating, notes, highlights, recommender, date_reviewed, owned_physically, needs_redux_review)
            VALUES ('{{Guid.NewGuid()}}', '{{Guid.NewGuid()}}', '{{project}}', 9, '', '', '', '2026-01-01', true, true);
            """);

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));

        Assert.False(await ColumnExistsAsync(connectionString, "reviews", "needs_redux_review"));
        Assert.Equal(1, await RowCountAsync(connectionString, "reviews"));
        Assert.Equal(0, await RowCountAsync(connectionString, "backlog_entries"));
    }

    /// <summary>Priority arrives with nothing marked: no entry is one until the reviewer says so.</summary>
    [Fact]
    public async Task Leave_existing_Backlog_Entries_not_priority()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using (var db = new AmbrosiaDbContext(
            new DbContextOptionsBuilder<AmbrosiaDbContext>().UseNpgsql(connectionString).Options))
        {
            await db.Database.MigrateAsync("20261012121218_DropNeedsReduxReview");
        }

        var project = Guid.NewGuid();
        await ExecuteAsync(
            connectionString,
            $$"""
            INSERT INTO projects (id, musicbrainz_id, artist, title, primary_type, secondary_types, first_release_date, genres)
            VALUES ('{{project}}', '{{Guid.NewGuid()}}', 'Nas', 'Illmatic', 'Album', '{}', '1994', '{}');
            INSERT INTO backlog_entries (id, user_id, project_id, date_added, recommender)
            VALUES ('{{Guid.NewGuid()}}', '{{Guid.NewGuid()}}', '{{project}}', '2026-01-01T12:00:00Z', 'Mom');
            """);

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));

        Assert.Equal(1, await RowCountAsync(connectionString, "backlog_entries WHERE NOT priority AND recommender = 'Mom'"));
    }

    /// <summary>No Date Recommended is invented for an entry that never had one.</summary>
    [Fact]
    public async Task Leave_existing_Backlog_Entries_with_no_date_recommended()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using (var db = new AmbrosiaDbContext(
            new DbContextOptionsBuilder<AmbrosiaDbContext>().UseNpgsql(connectionString).Options))
        {
            await db.Database.MigrateAsync("20261015145203_AddBacklogPriority");
        }

        var project = Guid.NewGuid();
        await ExecuteAsync(
            connectionString,
            $$"""
            INSERT INTO projects (id, musicbrainz_id, artist, title, primary_type, secondary_types, first_release_date, genres)
            VALUES ('{{project}}', '{{Guid.NewGuid()}}', 'Nas', 'Illmatic', 'Album', '{}', '1994', '{}');
            INSERT INTO backlog_entries (id, user_id, project_id, date_added, recommender, priority)
            VALUES ('{{Guid.NewGuid()}}', '{{Guid.NewGuid()}}', '{{project}}', '2026-01-01T12:00:00Z', 'Mom', true);
            """);

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));

        Assert.Equal(
            1,
            await RowCountAsync(
                connectionString,
                "backlog_entries WHERE date_recommended IS NULL AND priority AND recommender = 'Mom'"));
    }

    /// <summary>No Date Recommended is invented for a Review that never had one.</summary>
    [Fact]
    public async Task Leave_existing_Reviews_with_no_date_recommended()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using (var db = new AmbrosiaDbContext(
            new DbContextOptionsBuilder<AmbrosiaDbContext>().UseNpgsql(connectionString).Options))
        {
            await db.Database.MigrateAsync("20261015150617_AddBacklogDateRecommended");
        }

        var project = Guid.NewGuid();
        await ExecuteAsync(
            connectionString,
            $$"""
            INSERT INTO projects (id, musicbrainz_id, artist, title, primary_type, secondary_types, first_release_date, genres)
            VALUES ('{{project}}', '{{Guid.NewGuid()}}', 'Nas', 'Illmatic', 'Album', '{}', '1994', '{}');
            INSERT INTO reviews (id, user_id, project_id, rating, notes, highlights, recommender, date_reviewed, owned_physically)
            VALUES ('{{Guid.NewGuid()}}', '{{Guid.NewGuid()}}', '{{project}}', 9, '', '', 'Mom', '2026-01-01', true);
            """);

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));

        Assert.Equal(
            1,
            await RowCountAsync(connectionString, "reviews WHERE date_recommended IS NULL AND recommender = 'Mom' AND rating = 9"));
    }

    /// <summary>
    /// Every Guid already stamped on a Review or Backlog Entry becomes a User,
    /// unclaimed, so no row has to be rewritten and each environment can bind
    /// its owner's Clerk ID to the User that already owns their data. ADR-0014.
    /// </summary>
    [Fact]
    public async Task Make_a_User_of_every_user_already_owning_Reviews_or_Backlog_Entries()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using (var db = new AmbrosiaDbContext(
            new DbContextOptionsBuilder<AmbrosiaDbContext>().UseNpgsql(connectionString).Options))
        {
            await db.Database.MigrateAsync("20261015151858_AddReviewDateRecommended");
        }

        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var backlogOnly = Guid.NewGuid();
        var illmatic = Guid.NewGuid();
        var acidRap = Guid.NewGuid();
        await ExecuteAsync(
            connectionString,
            $$"""
            INSERT INTO projects (id, musicbrainz_id, artist, title, primary_type, secondary_types, first_release_date, genres)
            VALUES ('{{illmatic}}', '{{Guid.NewGuid()}}', 'Nas', 'Illmatic', 'Album', '{}', '1994', '{}'),
                   ('{{acidRap}}', '{{Guid.NewGuid()}}', 'Chance the Rapper', 'Acid Rap', 'Album', '{}', '2013', '{}');
            INSERT INTO reviews (id, user_id, project_id, rating, notes, highlights, recommender, date_reviewed, owned_physically)
            VALUES ('{{Guid.NewGuid()}}', '{{first}}', '{{illmatic}}', 9, '', '', '', '2026-01-01', true),
                   ('{{Guid.NewGuid()}}', '{{first}}', '{{acidRap}}', 6, '', '', '', '2026-01-02', false),
                   ('{{Guid.NewGuid()}}', '{{second}}', '{{illmatic}}', 7, '', '', '', '2026-01-03', false);
            INSERT INTO backlog_entries (id, user_id, project_id, date_added, recommender, priority)
            VALUES ('{{Guid.NewGuid()}}', '{{first}}', '{{acidRap}}', '2026-01-01T12:00:00Z', '', false),
                   ('{{Guid.NewGuid()}}', '{{backlogOnly}}', '{{illmatic}}', '2026-01-01T12:00:00Z', '', false);
            """);

        Assert.Equal(0, await MigratorEntrypoint.RunAsync(connectionString, NullLogger.Instance));

        Assert.Equal(3, await RowCountAsync(connectionString, "users"));
        Assert.Equal(
            3,
            await RowCountAsync(
                connectionString,
                $"users WHERE clerk_user_id IS NULL AND id IN ('{first}', '{second}', '{backlogOnly}')"));
        Assert.Equal(2, await RowCountAsync(connectionString, $"reviews WHERE user_id = '{first}'"));
        Assert.Equal(1, await RowCountAsync(connectionString, $"reviews WHERE user_id = '{second}'"));
        Assert.Equal(1, await RowCountAsync(connectionString, $"backlog_entries WHERE user_id = '{first}'"));
        Assert.Equal(1, await RowCountAsync(connectionString, $"backlog_entries WHERE user_id = '{backlogOnly}'"));
    }

    private static async Task<bool> ColumnExistsAsync(string connectionString, string table, string column)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = @table AND column_name = @column)",
            connection);
        command.Parameters.AddWithValue("table", table);
        command.Parameters.AddWithValue("column", column);
        return (bool)(await command.ExecuteScalarAsync())!;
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
