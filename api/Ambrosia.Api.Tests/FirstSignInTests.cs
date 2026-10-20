using System.Net;
using System.Net.Http.Json;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

/// <summary>
/// A User exists in Ambrosia from their first signed-in request: there is no
/// separate sign-up and no webhook (ADR-0014).
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class FirstSignInTests(PostgresFixture postgres)
{
    [Fact]
    public async Task A_first_sign_in_starts_with_an_empty_library()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(seedFixtures: true);
        await using var factory = new AmbrosiaApiFactory(connectionString);
        using var newcomer = factory.CreateClientFor("user_test_newcomer");

        Assert.Empty(await newcomer.ListReviewsAsync());
        Assert.Empty(await newcomer.ListBacklogAsync());
    }

    [Fact]
    public async Task A_first_sign_in_can_write_straight_away()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString);
        using var newcomer = factory.CreateClientFor("user_test_newcomer");

        var created = await newcomer.PostAsJsonAsync("/api/reviews", NewReview.Of(FakeCatalog.Unreviewed));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Single(await newcomer.ListReviewsAsync());
    }

    /// <summary>
    /// A browser opening the app fires several requests at once, and every one
    /// of them is the first for a new User. None may fail, and they must all
    /// land on the same User.
    /// </summary>
    [Fact]
    public async Task Concurrent_first_requests_all_succeed_as_one_User()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString);
        var clients = Enumerable.Range(0, 12).Select(_ => factory.CreateClientFor("user_test_newcomer")).ToArray();

        var responses = await Task.WhenAll(clients.Select(c => c.GetAsync($"/api/reviews?{ListPages.Whole}")));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        (await clients[0].PostAsJsonAsync("/api/reviews", NewReview.Of(FakeCatalog.Unreviewed)))
            .EnsureSuccessStatusCode();
        Assert.Single(await clients[^1].ListReviewsAsync());

        foreach (var client in clients)
        {
            client.Dispose();
        }
    }
}
