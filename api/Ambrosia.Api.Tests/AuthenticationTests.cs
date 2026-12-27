using System.Net;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

/// <summary>
/// The API trusts nobody without a token, whatever network it sits on: every
/// endpoint but health refuses a request that is not signed in.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class AuthenticationTests(PostgresFixture postgres)
{
    private static readonly (string Method, string Path)[] Endpoints =
    [
        ("GET", "/api/reviews"),
        ("POST", "/api/reviews"),
        ("GET", "/api/reviews/picker-values"),
        ("GET", $"/api/reviews/{Guid.NewGuid()}"),
        ("PATCH", $"/api/reviews/{Guid.NewGuid()}"),
        ("DELETE", $"/api/reviews/{Guid.NewGuid()}"),
        ("GET", "/api/projects/search?query=nas"),
        ("GET", "/api/backlog"),
        ("POST", "/api/backlog"),
        ("GET", "/api/backlog/random"),
        ("GET", "/api/backlog/picker-values"),
        ("GET", $"/api/backlog/{Guid.NewGuid()}"),
        ("PATCH", $"/api/backlog/{Guid.NewGuid()}"),
        ("DELETE", $"/api/backlog/{Guid.NewGuid()}"),
        ("GET", "/api/stats"),
    ];

    public static TheoryData<string> Credentials => ["none", "garbage", "expired", "wrongly signed", "wrong issuer"];

    [Theory]
    [MemberData(nameof(Credentials))]
    public async Task Every_endpoint_refuses_a_request_that_is_not_signed_in(string credentials)
    {
        await using var factory = new AmbrosiaApiFactory(await postgres.CreateMigratedDatabaseAsync());
        using var client = credentials switch
        {
            "none" => factory.CreateAnonymousClient(),
            "garbage" => factory.CreateClientWith("not-a-token"),
            "expired" => factory.CreateClientWith(
                TestTokens.For(AmbrosiaApiFactory.DefaultClerkUserId, expires: DateTimeOffset.UtcNow.AddHours(-1))),
            "wrongly signed" => factory.CreateClientWith(
                TestTokens.For(AmbrosiaApiFactory.DefaultClerkUserId, key: TestTokens.StrangerKey)),
            "wrong issuer" => factory.CreateClientWith(
                TestTokens.For(AmbrosiaApiFactory.DefaultClerkUserId, issuer: "https://someone-else.test")),
            _ => throw new ArgumentOutOfRangeException(nameof(credentials)),
        };

        foreach (var (method, path) in Endpoints)
        {
            var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

            Assert.True(
                response.StatusCode == HttpStatusCode.Unauthorized,
                $"{method} {path} answered {(int)response.StatusCode}, expected 401");
        }
    }

    [Fact]
    public async Task A_valid_token_gets_through()
    {
        await using var factory = new AmbrosiaApiFactory(await postgres.CreateMigratedDatabaseAsync());
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/reviews?{ListPages.Whole}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
