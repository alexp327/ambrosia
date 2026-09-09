namespace Ambrosia.Api.Configuration;

/// <summary>
/// Reads the configuration the API cannot run without. Every failure here is a
/// startup failure with a message that names the missing key, because this
/// stack is deployed by an agent while nobody is watching the logs.
/// </summary>
public static class AmbrosiaConfiguration
{
    public const string ConnectionStringName = "Ambrosia";

    public static AmbrosiaOptions ReadOptions(IConfiguration configuration)
    {
        var raw = configuration[$"{AmbrosiaOptions.SectionName}:UserId"];

        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException(
                $"Configuration '{AmbrosiaOptions.SectionName}:UserId' is required and was not set.");
        }

        if (!Guid.TryParse(raw, out var userId))
        {
            throw new InvalidOperationException(
                $"Configuration '{AmbrosiaOptions.SectionName}:UserId' must be a UUID; got '{raw}'.");
        }

        return new AmbrosiaOptions { UserId = userId };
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
