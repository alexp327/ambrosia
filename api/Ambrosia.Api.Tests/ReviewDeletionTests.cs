using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Data;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class ReviewDeletionTests(PostgresFixture postgres) : IDisposable
{
    private readonly List<AmbrosiaApiFactory> _factories = [];

    [Fact]
    public async Task Remove_a_review_from_both_the_single_read_and_the_list()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        var seeded = Seeded.Reviews;

        var deleted = await client.DeleteAsync($"/api/reviews/{seeded[0].Id}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var read = await client.GetAsync($"/api/reviews/{seeded[0].Id}");
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);

        var reviews = await client.ListReviewsAsync();
        Assert.Equal(seeded.Count - 1, reviews!.Length);
    }

    [Fact]
    public async Task Leave_the_project_behind_so_it_can_be_reviewed_again()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        using var client = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);

        await client.DeleteAsync($"/api/reviews/{Seeded.Reviews[0].Id}");

        var recreated = await client.PostAsJsonAsync(
            "/api/reviews", NewReview.Of(FakeCatalog.FixtureCandidates[0]));

        Assert.Equal(HttpStatusCode.Created, recreated.StatusCode);

        // The same Project row, not a second one: deleting a Review leaves the
        // Project it was about, and its identifier is its identity (ADR-0001).
        var project = (await recreated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("project");
        Assert.Equal(FixtureData.Projects[0].Id, project.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Do_not_delete_a_review_belonging_to_a_different_user()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        var seeded = Seeded.Reviews[0];

        using var someoneElse = Client(connectionString, "user_test_someone_else");
        var response = await someoneElse.DeleteAsync($"/api/reviews/{seeded.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        using var mine = Client(connectionString, AmbrosiaApiFactory.DefaultClerkUserId);
        var read = await mine.GetAsync($"/api/reviews/{seeded.Id}");
        read.EnsureSuccessStatusCode();
    }

    private HttpClient Client(string connectionString, string userId)
    {
        var factory = new AmbrosiaApiFactory(connectionString);
        _factories.Add(factory);
        return factory.CreateClientFor(userId);
    }

    public void Dispose()
    {
        foreach (var factory in _factories)
        {
            factory.Dispose();
        }
    }
}
