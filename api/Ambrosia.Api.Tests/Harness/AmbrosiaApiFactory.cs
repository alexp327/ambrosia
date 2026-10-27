using System.Net.Http.Headers;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Catalog;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// Boots the real application in-process and exercises it over real HTTP. This
/// is the primary test seam: everything below it is reached into only where an
/// ADR says so.
///
/// Clients are signed in the way a browser is, with a bearer token, so the real
/// authentication pipeline runs on every request. The one thing swapped is the
/// key the tokens are checked against: the host trusts
/// <see cref="TestTokens.SigningKey"/> rather than fetching the identity
/// provider's.
///
/// The two outbound services are always replaced, never merely defaulted: a run
/// of this suite must not be able to contact MusicBrainz even by accident.
/// ADR-0009. A test given a <c>catalogueWire</c> keeps the real catalogue
/// client instead, with its connections made to that stub in memory
/// (<see cref="InMemoryWire"/>), so its calls are traced as the app's are.
///
/// Spans, logs and metrics go to <see cref="Spans"/>, <see cref="Logs"/> and
/// <see cref="Metrics"/> in place of OTLP, so a test can assert on what would
/// leave the process. ADR-0016, ADR-0017.
///
/// Configuration the app reads — the token authority, telemetry settings — is
/// given as <c>settings</c>, which override the defaults set here.
/// </summary>
public sealed class AmbrosiaApiFactory(
    string? connectionString,
    IProjectCatalog? catalog = null,
    ICoverArtSource? coverArt = null,
    TimeProvider? time = null,
    StubTransport? catalogueWire = null,
    IReadOnlyDictionary<string, string?>? settings = null) : WebApplicationFactory<Program>
{
    /// <summary>Every span the app exported, in place of OTLP.</summary>
    public CapturedSpans Spans { get; } = new();

    /// <summary>Every log record the app exported, in place of OTLP.</summary>
    public CapturedLogs Logs { get; } = new();

    /// <summary>Every metric series the app exported, collected on demand.</summary>
    public CapturedMetrics Metrics { get; } = new();

    /// <summary>Who <see cref="WebApplicationFactory{T}.CreateClient()"/> signs in as.</summary>
    public const string DefaultClerkUserId = "user_test_default";

    /// <summary>A client signed in as the named Clerk user.</summary>
    public HttpClient CreateClientFor(string clerkUserId) => CreateClientWith(TestTokens.For(clerkUserId));

    /// <summary>A client that sends this exact bearer token, valid or not.</summary>
    public HttpClient CreateClientWith(string token)
    {
        var client = CreateClient();
        SendToken(client, token);
        return client;
    }

    /// <summary>A client that sends no token at all.</summary>
    public HttpClient CreateAnonymousClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = null;
        return client;
    }

    /// <summary>
    /// Every client starts signed in as <see cref="DefaultClerkUserId"/>, so the
    /// tests that are not about identity never mention it.
    /// </summary>
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        SendToken(client, TestTokens.For(DefaultClerkUserId));
    }

    private static void SendToken(HttpClient client, string token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Ambrosia", connectionString);
        builder.UseSetting("Ambrosia:Auth:Authority", TestTokens.Issuer);
        builder.UseEnvironment("Testing");
        if (catalogueWire is not null)
        {
            // Plain HTTP: the in-memory wire carries no TLS. The name is
            // reserved and never resolved; nothing is dialled either way.
            builder.UseSetting("Ambrosia:Catalog:MusicBrainzBaseAddress", "http://catalogue.test/");
        }
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            if (catalogueWire is null)
            {
                services.RemoveAll<IProjectCatalog>();
                services.AddSingleton<IProjectCatalog>(catalog ?? new FakeCatalog());
            }
            else
            {
                // The real client and the real socket handler, so the call is
                // traced and metered; only the connection under it is the stub.
                services.AddHttpClient<IProjectCatalog, MusicBrainzCatalog>()
                    .ConfigurePrimaryHttpMessageHandler(() => InMemoryWire.To(catalogueWire));
            }

            services.RemoveAll<ICoverArtSource>();
            services.AddSingleton<ICoverArtSource>(coverArt ?? new FakeCoverArtSource());

            services.ConfigureOpenTelemetryTracerProvider(tracing =>
                tracing.AddProcessor(new SimpleActivityExportProcessor(Spans)));
            services.ConfigureOpenTelemetryLoggerProvider(logging =>
                logging.AddProcessor(new SimpleLogRecordExportProcessor(Logs)));
            services.ConfigureOpenTelemetryMeterProvider(metrics => metrics.AddReader(Metrics.Reader));

            // Runs after the app's own bearer setup, so it replaces the
            // metadata the app would fetch from the authority with a document
            // naming the test key. Issuer and lifetime are still checked.
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var configuration = new OpenIdConnectConfiguration { Issuer = TestTokens.Issuer };
                configuration.SigningKeys.Add(TestTokens.SigningKey);
                options.ConfigurationManager =
                    new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            });

            if (time is not null)
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(time);
            }
        });
    }
}
