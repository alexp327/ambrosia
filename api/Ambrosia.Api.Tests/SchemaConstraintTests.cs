using Ambrosia.Api.Data;
using Ambrosia.Api.Tests.Harness;
using Npgsql;

namespace Ambrosia.Api.Tests;

/// <summary>
/// The rules the API enforces are carried by the schema too, so they survive
/// anything that writes the database without going through it. The schema is
/// what is under test, so these read and write it with SQL (ADR-0004).
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class SchemaConstraintTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task A_rating_outside_one_to_ten_is_refused(int rating)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);

        var error = await Assert.ThrowsAsync<PostgresException>(
            () => InsertReviewAsync(connectionString, DefaultUserId, FixtureData.Projects[0].Id, rating));

        Assert.Contains("ck_reviews_rating_range", error.Message);
    }

    [Fact]
    public async Task A_user_cannot_hold_two_reviews_of_the_same_project()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        var userId = await InsertUserAsync(connectionString, clerkUserId: null);
        var projectId = FixtureData.Projects[0].Id;

        await InsertReviewAsync(connectionString, userId, projectId, rating: 5);

        var error = await Assert.ThrowsAsync<PostgresException>(
            () => InsertReviewAsync(connectionString, userId, projectId, rating: 6));

        Assert.Contains("IX_reviews_user_id_project_id", error.Message);
    }

    [Fact]
    public async Task A_user_cannot_hold_two_backlog_entries_for_the_same_project()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        var userId = await InsertUserAsync(connectionString, clerkUserId: null);
        var projectId = FixtureData.Projects[0].Id;

        await InsertBacklogEntryAsync(connectionString, userId, projectId);

        var error = await Assert.ThrowsAsync<PostgresException>(
            () => InsertBacklogEntryAsync(connectionString, userId, projectId));

        Assert.Contains("IX_backlog_entries_user_id_project_id", error.Message);
    }

    [Fact]
    public async Task Two_users_can_each_backlog_the_same_project()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        var projectId = FixtureData.Projects[0].Id;

        await InsertBacklogEntryAsync(connectionString, await InsertUserAsync(connectionString, clerkUserId: null), projectId);
        await InsertBacklogEntryAsync(connectionString, await InsertUserAsync(connectionString, clerkUserId: null), projectId);
    }

    [Fact]
    public async Task A_review_for_a_user_who_does_not_exist_is_refused()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);

        var error = await Assert.ThrowsAsync<PostgresException>(
            () => InsertReviewAsync(connectionString, Guid.NewGuid(), FixtureData.Projects[0].Id, rating: 5));

        Assert.Contains("FK_reviews_users_user_id", error.Message);
    }

    [Fact]
    public async Task A_backlog_entry_for_a_user_who_does_not_exist_is_refused()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);

        var error = await Assert.ThrowsAsync<PostgresException>(
            () => InsertBacklogEntryAsync(connectionString, Guid.NewGuid(), FixtureData.Projects[0].Id));

        Assert.Contains("FK_backlog_entries_users_user_id", error.Message);
    }

    [Fact]
    public async Task Two_users_cannot_share_a_clerk_id()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();

        await InsertUserAsync(connectionString, "user_2abc");

        var error = await Assert.ThrowsAsync<PostgresException>(
            () => InsertUserAsync(connectionString, "user_2abc"));

        Assert.Contains("IX_users_clerk_user_id", error.Message);
    }

    /// <summary>Every User the migration made starts unclaimed, and there can be many.</summary>
    [Fact]
    public async Task Any_number_of_users_can_be_unclaimed()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();

        await InsertUserAsync(connectionString, clerkUserId: null);
        await InsertUserAsync(connectionString, clerkUserId: null);
    }

    private static readonly Guid DefaultUserId = Guid.Parse(AmbrosiaApiFactory.DefaultUserId);

    private static async Task<Guid> InsertUserAsync(string connectionString, string? clerkUserId)
    {
        var id = Guid.NewGuid();
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO users (id, clerk_user_id, created_at) VALUES (@id, @clerk_user_id, now())",
            connection);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("clerk_user_id", (object?)clerkUserId ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
        return id;
    }

    private static async Task InsertBacklogEntryAsync(string connectionString, Guid userId, Guid projectId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO backlog_entries (id, user_id, project_id, date_added, recommender)
            VALUES (@id, @user_id, @project_id, now(), '')
            """,
            connection);
        command.Parameters.AddWithValue("id", Guid.NewGuid());
        command.Parameters.AddWithValue("user_id", userId);
        command.Parameters.AddWithValue("project_id", projectId);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task InsertReviewAsync(
        string connectionString, Guid userId, Guid projectId, int rating)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO reviews
                (id, user_id, project_id, rating, notes, highlights, recommender,
                 date_reviewed, owned_physically)
            VALUES (@id, @user_id, @project_id, @rating, '', '', '', DATE '2026-01-01', false)
            """,
            connection);
        command.Parameters.AddWithValue("id", Guid.NewGuid());
        command.Parameters.AddWithValue("user_id", userId);
        command.Parameters.AddWithValue("project_id", projectId);
        command.Parameters.AddWithValue("rating", rating);
        await command.ExecuteNonQueryAsync();
    }
}
