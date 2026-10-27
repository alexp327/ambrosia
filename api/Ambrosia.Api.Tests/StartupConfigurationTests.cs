using System.Net;
using System.Net.Sockets;
using Ambrosia.Api.Tests.Harness;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;

namespace Ambrosia.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class StartupConfigurationTests(PostgresFixture postgres)
{
    /// <summary>
    /// Without an authority there is nobody to trust, and an API that started
    /// anyway would answer every request 401 with nothing in the logs to say why.
    /// </summary>
    [Fact]
    public async Task The_api_fails_fast_when_the_token_authority_is_absent()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        await using var factory = new AmbrosiaApiFactory(connectionString, authority: null);

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("Ambrosia:Auth:Authority", error.Message);
    }

    [Fact]
    public async Task The_api_fails_fast_when_the_token_authority_is_not_an_https_url()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        await using var factory = new AmbrosiaApiFactory(connectionString, authority: "wealthy-hare-35");

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("must be an https URL", error.Message);
    }

    [Fact]
    public void The_api_fails_fast_when_the_connection_string_is_absent()
    {
        using var factory = new AmbrosiaApiFactory(connectionString: null);

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("Ambrosia", error.Message);
    }

    /// <summary>
    /// Locally, in CI and here, nothing is configured to receive telemetry, and
    /// an exporter left on would spend every request retrying a Collector that
    /// is not there. Its defaults are the standard OTLP ports, so nothing
    /// arriving on them is nothing exported.
    /// </summary>
    [Fact]
    public async Task The_api_exports_nothing_when_no_otlp_endpoint_is_set()
    {
        using var grpc = Listen(4317);
        using var http = Listen(4318);
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(connectionString);
        using var client = factory.CreateClient();

        (await client.GetAsync($"/api/reviews?{ListPages.Whole}")).EnsureSuccessStatusCode();
        factory.Services.GetRequiredService<TracerProvider>().ForceFlush();

        Assert.False(grpc.Pending(), "something connected to the default OTLP gRPC port");
        Assert.False(http.Pending(), "something connected to the default OTLP HTTP port");
    }

    [Fact]
    public async Task The_api_exports_traces_to_the_configured_otlp_endpoint()
    {
        await using var collector = new LoopbackServer();
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        await using var factory = new AmbrosiaApiFactory(
            connectionString,
            settings: new Dictionary<string, string?>
            {
                ["OTEL_EXPORTER_OTLP_ENDPOINT"] = collector.Address.ToString().TrimEnd('/'),
                ["OTEL_EXPORTER_OTLP_PROTOCOL"] = "http/protobuf",
            });
        using var client = factory.CreateClient();

        (await client.GetAsync($"/api/reviews?{ListPages.Whole}")).EnsureSuccessStatusCode();
        // The request's span ends just after its response, so flush until it
        // has been sent rather than once.
        var tracing = factory.Services.GetRequiredService<TracerProvider>();
        for (var attempt = 0; attempt < 50 && !collector.Requests.Contains("/v1/traces"); attempt++)
        {
            tracing.ForceFlush();
            await Task.Delay(100);
        }

        Assert.Contains("/v1/traces", collector.Requests);
    }

    private static TcpListener Listen(int port)
    {
        var listener = new TcpListener(IPAddress.IPv6Any, port);
        listener.Server.DualMode = true;
        listener.Start();
        return listener;
    }
}
