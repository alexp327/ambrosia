using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Data;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class ReviewCreationTests(PostgresFixture postgres) : IDisposable
{
    private static readonly Guid UserId = Guid.Parse(AmbrosiaApiFactory.DefaultUserId);
    private const string SomeoneElse = "7c9e4a11-0000-4000-8000-000000000abc";

    private readonly List<AmbrosiaApiFactory> _factories = [];

    private static object AReviewOf(Guid projectId) => new
    {
        projectId,
        rating = 8,
        notes = "Everything I thought about it.",
        highlights = "The closing track",
        recommender = "A friend",
        dateReviewed = "2026-03-04",
        ownsVinyl = true,
        needsReduxReview = true,
    };

    [Fact]
    public async Task Read_a_created_review_back_with_every_field_intact()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await ProjectSeed.InsertAsync(connectionString, FixtureData.Projects[0]);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var created = await client.PostAsJsonAsync("/api/reviews", AReviewOf(FixtureData.Projects[0].Id));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var review = await client.GetFromJsonAsync<JsonElement>($"/api/reviews/{id}");
        Assert.Equal(8, review.GetProperty("rating").GetInt32());
        Assert.Equal("Everything I thought about it.", review.GetProperty("notes").GetString());
        Assert.Equal("The closing track", review.GetProperty("highlights").GetString());
        Assert.Equal("A friend", review.GetProperty("recommender").GetString());
        Assert.Equal("2026-03-04", review.GetProperty("dateReviewed").GetString());
        Assert.True(review.GetProperty("ownsVinyl").GetBoolean());
        Assert.True(review.GetProperty("needsReduxReview").GetBoolean());
        Assert.Equal(
            FixtureData.Projects[0].Title,
            review.GetProperty("project").GetProperty("title").GetString());
    }

    [Fact]
    public async Task Show_a_created_review_in_the_list_straight_away()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await ProjectSeed.InsertAsync(connectionString, FixtureData.Projects[0]);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        await client.PostAsJsonAsync("/api/reviews", AReviewOf(FixtureData.Projects[0].Id));

        var reviews = await client.GetFromJsonAsync<JsonElement[]>("/api/reviews");
        Assert.Single(reviews!);
    }

    [Fact]
    public async Task Refuse_a_second_review_of_a_project_and_name_the_first()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        var alreadyReviewed = FixtureData.ReviewsFor(UserId)[0];

        var response = await client.PostAsJsonAsync(
            "/api/reviews", AReviewOf(FixtureData.Projects[0].Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var conflict = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(alreadyReviewed.Id, conflict.GetProperty("existingReviewId").GetGuid());
    }

    [Fact]
    public async Task Let_two_different_users_review_the_same_project()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var someoneElse = Client(connectionString, SomeoneElse);

        var response = await someoneElse.PostAsJsonAsync(
            "/api/reviews", AReviewOf(FixtureData.Projects[0].Id));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var theirs = await someoneElse.GetFromJsonAsync<JsonElement[]>("/api/reviews");
        Assert.Single(theirs!);

        using var mine = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);
        var ours = await mine.GetFromJsonAsync<JsonElement[]>("/api/reviews");
        Assert.Equal(FixtureData.ReviewsFor(UserId).Count, ours!.Length);
    }

    [Fact]
    public async Task Ignore_a_user_identifier_sent_by_the_client()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await ProjectSeed.InsertAsync(connectionString, FixtureData.Projects[0]);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var response = await client.PostAsJsonAsync("/api/reviews", new
        {
            userId = SomeoneElse,
            projectId = FixtureData.Projects[0].Id,
            rating = 5,
            dateReviewed = "2026-03-04",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        // It landed on the configured user, not the one the client asked for.
        var reviews = await client.GetFromJsonAsync<JsonElement[]>("/api/reviews");
        Assert.Single(reviews!);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task Reject_a_rating_outside_one_to_ten_and_persist_nothing(int rating)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await ProjectSeed.InsertAsync(connectionString, FixtureData.Projects[0]);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var response = await client.PostAsJsonAsync("/api/reviews", new
        {
            projectId = FixtureData.Projects[0].Id,
            rating,
            dateReviewed = "2026-03-04",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var reviews = await client.GetFromJsonAsync<JsonElement[]>("/api/reviews");
        Assert.Empty(reviews!);
    }

    [Fact]
    public async Task Refuse_a_review_of_a_project_that_does_not_exist()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var response = await client.PostAsJsonAsync("/api/reviews", AReviewOf(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Offer_every_project_the_chooser_can_pick_from()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultUserId);

        var projects = await client.GetFromJsonAsync<JsonElement[]>("/api/projects");

        Assert.Equal(FixtureData.Projects.Count, projects!.Length);
        Assert.Contains(projects, p => p.GetProperty("title").GetString() == FixtureData.Projects[1].Title
            && p.GetProperty("type").GetString() == "Mixtape");
    }

    private HttpClient Client(string connectionString, string userId)
    {
        var factory = new AmbrosiaApiFactory(connectionString, userId);
        _factories.Add(factory);
        return factory.CreateClient();
    }

    public void Dispose()
    {
        foreach (var factory in _factories)
        {
            factory.Dispose();
        }
    }
}
