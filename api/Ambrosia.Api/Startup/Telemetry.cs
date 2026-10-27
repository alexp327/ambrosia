using Ambrosia.Api.Configuration;
using Microsoft.AspNetCore.Http.Features;
using Npgsql;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Ambrosia.Api.Startup;

/// <summary>
/// Every request traced, with its database and catalogue calls inside it, and
/// sent over OTLP to the VM's Collector. The API does not know where the data
/// ends up; the Collector does (ADR-0016).
///
/// Instrumentation is always on; only the exporter depends on configuration.
/// With no endpoint nothing leaves the process, so local runs, CI and tests
/// behave as they did before telemetry existed.
/// </summary>
public static class Telemetry
{
    public const string ServiceName = "ambrosia-api";

    /// <summary>
    /// The internal User Guid, never the Clerk ID or anything from the token: a
    /// trace says which library a problem touched without saying whose account
    /// it is. Spans only — on a metric it would blow the free tier's series cap.
    /// </summary>
    public const string UserIdAttribute = "ambrosia.user.id";

    /// <summary>Where <c>Program.cs</c> maps health; kept in step with it.</summary>
    private static readonly HashSet<string> HealthPaths = new(StringComparer.OrdinalIgnoreCase) { "/health", "/api/health" };

    public static IServiceCollection AddAmbrosiaTelemetry(this IServiceCollection services, TelemetryOptions options)
    {
        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(ServiceName)
                .AddAttributes([new("deployment.environment.name", options.Environment)]))
            .WithTracing(tracing =>
            {
                tracing
                    // Compose and Caddy probe health every few seconds. A
                    // filtered request is unsampled, so the database check
                    // under it is dropped with it rather than orphaned. Every
                    // other trace is kept: the default sampler keeps all.
                    .AddAspNetCoreInstrumentation(aspNet => aspNet.Filter = context =>
                        !HealthPaths.Contains(context.Request.Path.Value ?? string.Empty))
                    // The MusicBrainz and Cover Art Archive clients: a slow or
                    // failed search shows which service it was waiting on.
                    .AddHttpClientInstrumentation()
                    .AddNpgsql();

                if (options.OtlpEndpoint is not null)
                {
                    // Endpoint, protocol and headers come from the standard
                    // OTEL_EXPORTER_OTLP_* variables.
                    tracing.AddOtlpExporter();
                }
            });

        return services;
    }

    /// <summary>
    /// Tags the request's server span once the token has named a User. Called
    /// from the middleware that resolves them, the only place that knows.
    /// </summary>
    public static void TagUser(HttpContext context, Guid userId) =>
        context.Features.Get<IHttpActivityFeature>()?.Activity.SetTag(UserIdAttribute, userId.ToString());
}
