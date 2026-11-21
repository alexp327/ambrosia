namespace Ambrosia.Api.Startup;

/// <summary>
/// Where health is answered. One list, because telemetry has to leave out
/// exactly the paths <c>Program.cs</c> maps: a path mapped but not filtered
/// would trace every probe.
/// </summary>
public static class HealthPaths
{
    /// <summary>What compose probes, on the API's own port.</summary>
    public const string Direct = "/health";

    /// <summary>The same check through Caddy, which proxies only <c>/api/*</c> here.</summary>
    public const string ThroughCaddy = "/api/health";

    public static IReadOnlyList<string> All { get; } = [Direct, ThroughCaddy];
}
