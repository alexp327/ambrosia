namespace Ambrosia.Api.Configuration;

/// <summary>
/// Where telemetry goes and what it is labelled with. Production and staging
/// share one Collector and one Grafana Cloud stack (ADR-0016), so the
/// environment name is the only thing that keeps their numbers apart.
/// </summary>
public sealed class TelemetryOptions
{
    public const string SectionName = "Ambrosia:Telemetry";

    /// <summary>
    /// The standard OpenTelemetry variable, read as-is so the exporter and this
    /// switch can never disagree about whether there is somewhere to send to.
    /// </summary>
    public const string OtlpEndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary><c>production</c>, <c>staging</c>, or <c>local</c> anywhere else.</summary>
    public string Environment { get; init; } = "local";

    /// <summary>
    /// Null means nothing is exported: locally, in CI and in tests the API logs
    /// to the console and sends nothing anywhere.
    /// </summary>
    public Uri? OtlpEndpoint { get; init; }
}
