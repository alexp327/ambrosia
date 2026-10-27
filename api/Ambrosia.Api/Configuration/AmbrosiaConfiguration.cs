namespace Ambrosia.Api.Configuration;

/// <summary>
/// Reads the configuration the API cannot run without. Every failure here is a
/// startup failure with a message that names the missing key, because this
/// stack is deployed by an agent while nobody is watching the logs.
/// </summary>
public static class AmbrosiaConfiguration
{
    public const string ConnectionStringName = "Ambrosia";

    /// <summary>
    /// Who signs the tokens the API trusts. Required: an API that started
    /// without it would refuse every request with nothing to say why.
    /// </summary>
    public static AuthOptions ReadAuthOptions(IConfiguration configuration)
    {
        var key = $"{AuthOptions.SectionName}:Authority";
        var raw = configuration[key];

        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException($"Configuration '{key}' is required and was not set.");
        }

        // Tokens are checked against keys fetched from here, so it must be
        // the real thing over TLS; a bare instance name is a likely typo.
        if (!Uri.TryCreate(raw, UriKind.Absolute, out var authority) || authority.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException($"Configuration '{key}' must be an https URL; got '{raw}'.");
        }

        return new AuthOptions { Authority = raw.TrimEnd('/') };
    }

    /// <summary>
    /// How the outbound services are reached. Every value has a working default,
    /// because a deployment that forgot to configure search should still serve
    /// the reviews it already has. The one thing checked is that the application
    /// still identifies itself: a blank user agent gets the deployment blocked
    /// by MusicBrainz, which is a failure worth catching at startup.
    /// </summary>
    public static CatalogOptions ReadCatalogOptions(IConfiguration configuration)
    {
        var options = configuration.GetSection(CatalogOptions.SectionName).Get<CatalogOptions>()
            ?? new CatalogOptions();

        if (string.IsNullOrWhiteSpace(options.UserAgent))
        {
            throw new InvalidOperationException(
                $"Configuration '{CatalogOptions.SectionName}:UserAgent' must identify this "
                + "application with contact information, and was set to nothing.");
        }

        if (!string.Equals(options.Source, CatalogOptions.MusicBrainzSource, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(options.Source, CatalogOptions.FixtureSource, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Configuration '{CatalogOptions.SectionName}:Source' must be "
                + $"'{CatalogOptions.MusicBrainzSource}' or '{CatalogOptions.FixtureSource}'; "
                + $"got '{options.Source}'.");
        }

        return options;
    }

    /// <summary>
    /// Both values are optional: an API with nowhere to send telemetry still
    /// serves, and one that forgot its environment name labels itself local
    /// rather than passing for production. A malformed endpoint is the one
    /// failure, because it would otherwise lose every span without a word.
    /// </summary>
    public static TelemetryOptions ReadTelemetryOptions(IConfiguration configuration)
    {
        var environment = configuration[$"{TelemetryOptions.SectionName}:Environment"];
        var rawEndpoint = configuration[TelemetryOptions.OtlpEndpointKey];

        Uri? endpoint = null;
        if (!string.IsNullOrWhiteSpace(rawEndpoint)
            && !Uri.TryCreate(rawEndpoint, UriKind.Absolute, out endpoint))
        {
            throw new InvalidOperationException(
                $"Configuration '{TelemetryOptions.OtlpEndpointKey}' must be an absolute URL; got '{rawEndpoint}'.");
        }

        return new TelemetryOptions
        {
            Environment = string.IsNullOrWhiteSpace(environment) ? TelemetryOptions.LocalEnvironment : environment,
            OtlpEndpoint = endpoint,
        };
    }

    public static string ReadConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is required and was not set.");
        }

        return connectionString;
    }
}
