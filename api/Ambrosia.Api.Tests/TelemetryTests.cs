using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Ambrosia.Api.Startup;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

/// <summary>
/// What a request leaves behind in telemetry, read off the spans the app would
/// export. The test host swaps OTLP for an in-memory exporter; everything else
/// — instrumentation, filtering, the tags the app adds — is the app's own.
/// ADR-0016, ADR-0017.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class TelemetryTests(PostgresFixture postgres)
{
    private const string ClerkUserId = "user_test_traced";

    /// <summary>
    /// The internal id is exposed by no endpoint, so it is pinned down by what
    /// it must do: name one User the same way on every request, tell two Users
    /// apart, and be a Guid rather than anything from the token.
    /// </summary>
    [Fact]
    public async Task An_authenticated_request_is_traced_as_the_internal_User()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString);
        using var traced = factory.CreateClientFor(ClerkUserId);
        using var other = factory.CreateClientFor("user_test_other");

        var first = await TracedUserIdAsync(factory, traced, CancellationToken.None);
        var again = await TracedUserIdAsync(factory, traced, CancellationToken.None);
        var someoneElse = await TracedUserIdAsync(factory, other, CancellationToken.None);

        Assert.True(Guid.TryParse(first, out _), $"'{first}' is not an internal User id");
        Assert.Equal(first, again);
        Assert.NotEqual(first, someoneElse);
    }

    [Fact]
    public async Task Spans_name_the_service_and_the_environment_they_came_from()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(
            connectionString,
            settings: new Dictionary<string, string?> { ["Ambrosia:Telemetry:Environment"] = "staging" });
        using var client = factory.CreateClient();

        var (request, traceId) = Traced.Request(HttpMethod.Get, $"/api/reviews?{ListPages.Whole}");
        (await client.SendAsync(request)).EnsureSuccessStatusCode();
        await factory.Spans.TraceOfRequestAsync(traceId, CancellationToken.None);

        Assert.Equal("ambrosia-api", factory.Spans.Resource["service.name"]);
        Assert.Equal("staging", factory.Spans.Resource["deployment.environment.name"]);
    }

    /// <summary>
    /// Telemetry leaves the box for Grafana Cloud. The token and the Clerk ID
    /// would identify an account there, and a body is what the reviewer wrote;
    /// none of it goes. A first sign-in and a write are the request most likely
    /// to carry either, so that is the one checked.
    /// </summary>
    [Fact]
    public async Task No_credential_or_body_leaves_in_a_span()
    {
        const string body = "only-ever-in-the-request-body";
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString);
        var token = TestTokens.For(ClerkUserId);
        using var client = factory.CreateClientWith(token);

        var review = NewReview.Of(FakeCatalog.Unreviewed, recommender: body);
        var (request, traceId) = Traced.Request(HttpMethod.Post, "/api/reviews", JsonContent.Create(review));
        Assert.Equal(HttpStatusCode.Created, (await client.SendAsync(request)).StatusCode);

        var exported = (await factory.Spans.TraceOfRequestAsync(traceId, CancellationToken.None))
            .SelectMany(span => span.TagObjects.Select(tag => $"{tag.Key}={tag.Value}")
                .Concat(span.Events.SelectMany(e => e.Tags.Select(tag => $"{tag.Key}={tag.Value}")))
                .Append(span.DisplayName)
                .Append(span.StatusDescription ?? string.Empty))
            .ToArray();

        AssertNoneLeaked(exported, token, ClerkUserId, body);
    }

    /// <summary>
    /// When search is slow or failing, the trace has to show whether the time
    /// went to the catalogue (ADR-0002), so its call sits inside the request.
    /// </summary>
    [Fact]
    public async Task A_search_traces_its_catalogue_call_inside_the_request()
    {
        var musicBrainz = new StubTransport(StubTransport.Answering(HttpStatusCode.OK, """{ "release-groups": [] }"""));
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString, catalogueWire: musicBrainz);
        using var client = factory.CreateClient();

        var (request, traceId) = Traced.Request(HttpMethod.Get, "/api/projects/search?query=Illmatic");
        (await client.SendAsync(request)).EnsureSuccessStatusCode();

        var trace = await factory.Spans.TraceOfRequestAsync(traceId, CancellationToken.None);
        var server = Assert.Single(trace, span => span.Kind == ActivityKind.Server);
        var called = Assert.Single(musicBrainz.Requests).RequestUri!;
        var catalogue = Assert.Single(trace, span =>
            span.Kind == ActivityKind.Client && span.GetTagItem("server.address")?.ToString() == called.Host);
        Assert.Equal(server.SpanId, catalogue.ParentSpanId);
    }

    /// <summary>
    /// Compose and Caddy probe these every few seconds; traced, they would bury
    /// the requests anybody made. The database check behind them goes with
    /// them, not as a trace of its own.
    /// </summary>
    [Theory]
    [InlineData("/health")]
    [InlineData("/api/health")]
    public async Task Health_probes_leave_no_trace(string path)
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString);
        using var client = factory.CreateAnonymousClient();

        var (probe, probeTrace) = Traced.Request(HttpMethod.Get, path);
        (await client.SendAsync(probe)).EnsureSuccessStatusCode();

        // A traced request after it, so by the time its span is in the probe's
        // would have been too.
        var (after, afterTrace) = Traced.Request(HttpMethod.Get, "/api/reviews");
        await client.SendAsync(after);
        await factory.Spans.TraceOfRequestAsync(afterTrace, CancellationToken.None);

        Assert.Empty(factory.Spans.InTrace(probeTrace));
    }

    /// <summary>
    /// From a trace in Grafana to the logs written while it ran, and back: the
    /// log has to carry the request's trace id for that jump to exist.
    /// </summary>
    [Fact]
    public async Task A_log_written_during_a_request_carries_its_trace_id()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString);
        using var client = factory.CreateClient();

        var (request, traceId) = Traced.Request(HttpMethod.Get, $"/api/reviews?{ListPages.Whole}");
        (await client.SendAsync(request)).EnsureSuccessStatusCode();
        await factory.Spans.TraceOfRequestAsync(traceId, CancellationToken.None);

        Assert.Contains(factory.Logs.InTrace(traceId), log => log.Values.Any(value => value.Contains("ListReviews", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Logs leave the box for Grafana Cloud just as spans do, so the same
    /// things stay behind: the token, the Clerk ID, an email the token may
    /// carry, and what the reviewer wrote.
    /// </summary>
    [Fact]
    public async Task No_credential_email_or_body_leaves_in_a_log()
    {
        const string body = "only-ever-in-the-request-body";
        const string email = "reviewer@ambrosia.test";
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString);
        var token = TestTokens.For(ClerkUserId, email: email);
        using var client = factory.CreateClientWith(token);

        var review = NewReview.Of(FakeCatalog.Unreviewed, recommender: body);
        var (request, traceId) = Traced.Request(HttpMethod.Post, "/api/reviews", JsonContent.Create(review));
        Assert.Equal(HttpStatusCode.Created, (await client.SendAsync(request)).StatusCode);
        await factory.Spans.TraceOfRequestAsync(traceId, CancellationToken.None);

        var exported = factory.Logs.InTrace(traceId).SelectMany(log => log.Values).ToArray();

        AssertNoneLeaked(exported, token, ClerkUserId, email, body);
    }

    /// <summary>
    /// What the API overview dashboard is drawn from: requests served, the
    /// catalogue calls made for them, the database work, and the runtime
    /// underneath.
    /// </summary>
    [Fact]
    public async Task A_search_reports_server_catalogue_database_and_runtime_metrics()
    {
        var musicBrainz = new StubTransport(StubTransport.Answering(HttpStatusCode.OK, """{ "release-groups": [] }"""));
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString, catalogueWire: musicBrainz);
        using var client = factory.CreateClient();

        (await client.GetAsync("/api/projects/search?query=Illmatic")).EnsureSuccessStatusCode();

        var names = factory.Metrics.Collect().Select(series => series.Name).ToHashSet();
        Assert.Contains("http.server.request.duration", names);
        Assert.Contains("http.client.request.duration", names);
        Assert.Contains(names, name => name.StartsWith("db.client.", StringComparison.Ordinal));
        Assert.Contains(names, name => name.StartsWith("dotnet.", StringComparison.Ordinal));
    }

    /// <summary>
    /// Every distinct label value is a series, and the free tier caps active
    /// series (ADR-0016). A User id or a raw URL would make one per User or
    /// per Review; the route template makes one per endpoint. Who and which
    /// belong on spans.
    /// </summary>
    [Fact]
    public async Task Metrics_are_labelled_by_route_template_never_by_User_or_raw_URL()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString);
        using var client = factory.CreateClientFor(ClerkUserId);
        var reviewId = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/reviews/{reviewId}")).StatusCode);

        var userId = await TracedUserIdAsync(factory, client, CancellationToken.None);
        var series = factory.Metrics.Collect();
        var request = Assert.Single(series, s =>
            s.Name == "http.server.request.duration" && s.Labels.GetValueOrDefault("http.route") == "/api/reviews/{id:guid}");
        Assert.Equal("404", request.Labels["http.response.status_code"]);
        var values = series.SelectMany(s => s.Labels.Values).ToArray();
        Assert.DoesNotContain(values, value => value.Contains(reviewId.ToString(), StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(values, value => value.Contains(userId!, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(values, value => value.Contains(ClerkUserId, StringComparison.Ordinal));
    }

    /// <summary>
    /// Something was exported, and none of it contains the token, its
    /// signature or any of the other values. The signature alone is the secret
    /// part, and short enough to slip into a truncated value unnoticed.
    /// </summary>
    private static void AssertNoneLeaked(string[] exported, string token, params string[] others)
    {
        Assert.NotEmpty(exported);
        foreach (var secret in others.Prepend(token.Split('.')[2]).Prepend(token))
        {
            Assert.DoesNotContain(exported, value => value.Contains(secret, StringComparison.Ordinal));
        }
    }

    /// <summary>The internal User id a request by this client is traced as.</summary>
    private static async Task<string?> TracedUserIdAsync(
        AmbrosiaApiFactory factory,
        HttpClient client,
        CancellationToken cancellationToken)
    {
        var (request, traceId) = Traced.Request(HttpMethod.Get, $"/api/reviews?{ListPages.Whole}");
        (await client.SendAsync(request, cancellationToken)).EnsureSuccessStatusCode();
        var trace = await factory.Spans.TraceOfRequestAsync(traceId, cancellationToken);
        return Assert.Single(trace, span => span.Kind == ActivityKind.Server)
            .GetTagItem(Telemetry.UserIdAttribute)?.ToString();
    }
}
