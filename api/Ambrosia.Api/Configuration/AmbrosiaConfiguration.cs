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
