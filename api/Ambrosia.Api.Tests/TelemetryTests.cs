using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Ambrosia.Api.Tests.Harness;
using Npgsql;

namespace Ambrosia.Api.Tests;

/// <summary>
/// What a request leaves behind in telemetry, read off the spans the app would
/// export. The test host swaps OTLP for an in-memory exporter; everything else
/// — instrumentation, filtering, the tags the app adds — is the app's own.
/// ADR-0016.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class TelemetryTests(PostgresFixture postgres)
{
    private const string ClerkUserId = "user_test_traced";

    [Fact]
    public async Task An_authenticated_request_is_traced_as_the_internal_User()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString);
        using var client = factory.CreateClientFor(ClerkUserId);

        var (request, traceId) = Traced.Request(HttpMethod.Get, $"/api/reviews?{ListPages.Whole}");
        (await client.SendAsync(request)).EnsureSuccessStatusCode();

        var server = Assert.Single(await factory.Spans.TraceOfRequestAsync(traceId), span => span.Kind == ActivityKind.Server);
        Assert.Equal((await InternalIdOfAsync(connectionString, ClerkUserId)).ToString(), server.GetTagItem("ambrosia.user.id")?.ToString());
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
        await factory.Spans.TraceOfRequestAsync(traceId);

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

        var exported = (await factory.Spans.TraceOfRequestAsync(traceId))
            .SelectMany(span => span.TagObjects.Select(tag => $"{tag.Key}={tag.Value}")
                .Concat(span.Events.SelectMany(e => e.Tags.Select(tag => $"{tag.Key}={tag.Value}")))
                .Append(span.DisplayName)
                .Append(span.StatusDescription ?? string.Empty))
            .ToArray();

        Assert.NotEmpty(exported);
        Assert.DoesNotContain(exported, value => value.Contains(token, StringComparison.Ordinal));
        // The signature alone is the secret part, and short enough to slip
        // into a truncated value unnoticed.
        Assert.DoesNotContain(exported, value => value.Contains(token.Split('.')[2], StringComparison.Ordinal));
        Assert.DoesNotContain(exported, value => value.Contains(ClerkUserId, StringComparison.Ordinal));
        Assert.DoesNotContain(exported, value => value.Contains(body, StringComparison.Ordinal));
    }

    /// <summary>
    /// When search is slow or failing, the trace has to show whether the time
    /// went to the catalogue (ADR-0002), so its call sits inside the request.
    /// </summary>
    [Fact]
    public async Task A_search_traces_its_catalogue_call_inside_the_request()
    {
        await using var musicBrainz = new LoopbackServer("""{ "release-groups": [] }""");
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString, catalogueAddress: musicBrainz.Address);
        using var client = factory.CreateClient();

        var (request, traceId) = Traced.Request(HttpMethod.Get, "/api/projects/search?query=Illmatic");
        (await client.SendAsync(request)).EnsureSuccessStatusCode();

        var trace = await factory.Spans.TraceOfRequestAsync(traceId);
        var server = Assert.Single(trace, span => span.Kind == ActivityKind.Server);
        var catalogue = Assert.Single(trace, span =>
            span.Kind == ActivityKind.Client && span.GetTagItem("server.port")?.ToString() == musicBrainz.Address.Port.ToString());
        Assert.Equal(server.SpanId, catalogue.ParentSpanId);
        Assert.Single(musicBrainz.Requests);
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
        await factory.Spans.TraceOfRequestAsync(afterTrace);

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
        await factory.Spans.TraceOfRequestAsync(traceId);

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
        await factory.Spans.TraceOfRequestAsync(traceId);

        var exported = factory.Logs.InTrace(traceId).SelectMany(log => log.Values).ToArray();

        Assert.NotEmpty(exported);
        Assert.DoesNotContain(exported, value => value.Contains(token, StringComparison.Ordinal));
        Assert.DoesNotContain(exported, value => value.Contains(token.Split('.')[2], StringComparison.Ordinal));
        Assert.DoesNotContain(exported, value => value.Contains(ClerkUserId, StringComparison.Ordinal));
        Assert.DoesNotContain(exported, value => value.Contains(email, StringComparison.Ordinal));
        Assert.DoesNotContain(exported, value => value.Contains(body, StringComparison.Ordinal));
    }

    /// <summary>
    /// What the API overview dashboard is drawn from: requests served, the
    /// catalogue calls made for them, the database work, and the runtime
    /// underneath.
    /// </summary>
    [Fact]
    public async Task A_search_reports_server_catalogue_database_and_runtime_metrics()
    {
        await using var musicBrainz = new LoopbackServer("""{ "release-groups": [] }""");
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString, catalogueAddress: musicBrainz.Address);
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

        var series = factory.Metrics.Collect();
        var userId = await InternalIdOfAsync(connectionString, ClerkUserId);
        var request = Assert.Single(series, s =>
            s.Name == "http.server.request.duration" && s.Labels.GetValueOrDefault("http.route") == "/api/reviews/{id:guid}");
        Assert.Equal("404", request.Labels["http.response.status_code"]);
        var values = series.SelectMany(s => s.Labels.Values).ToArray();
        Assert.DoesNotContain(values, value => value.Contains(reviewId.ToString(), StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(values, value => value.Contains(userId.ToString(), StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(values, value => value.Contains(ClerkUserId, StringComparison.Ordinal));
    }

    private static async Task<Guid> InternalIdOfAsync(string connectionString, string clerkUserId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT id FROM users WHERE clerk_user_id = @clerk", connection);
        command.Parameters.AddWithValue("clerk", clerkUserId);
        return (Guid)(await command.ExecuteScalarAsync())!;
    }
}
