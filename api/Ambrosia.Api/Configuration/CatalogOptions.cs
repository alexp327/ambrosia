namespace Ambrosia.Api.Configuration;

/// <summary>
/// How this application talks to the outside world. Every value here exists
/// because ADR-0002 measured the catalogue failing roughly one request in four:
/// the defaults are the ones that make a flaky free service usable without
/// abusing it.
/// </summary>
public sealed class CatalogOptions
{
    public const string SectionName = "Ambrosia:Catalog";

    /// <summary>
    /// Which implementation answers a search. <c>musicbrainz</c> everywhere that
    /// matters; <c>fixture</c> for the compose stack and its browser journeys,
    /// which must never depend on a service that fails one call in four.
    /// </summary>
    public string Source { get; init; } = MusicBrainzSource;

    public const string MusicBrainzSource = "musicbrainz";

    public const string FixtureSource = "fixture";

    /// <summary>
    /// Sent on every outbound request. MusicBrainz asks applications to identify
    /// themselves with a contact address and blocks the ones that do not, so
    /// this is a requirement rather than a courtesy.
    /// </summary>
    public string UserAgent { get; init; } =
        "Ambrosia/0.1 ( https://github.com/alexp327/ambrosia )";

    public Uri MusicBrainzBaseAddress { get; init; } = new("https://musicbrainz.org/ws/2/");

    public Uri CoverArtBaseAddress { get; init; } = new("https://coverartarchive.org/");

    /// <summary>
    /// The smallest gap between two outbound requests to the same service.
    /// MusicBrainz's published limit is one per second, and exceeding it gets an
    /// address blocked rather than throttled.
    /// </summary>
    public TimeSpan MinimumRequestInterval { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Total tries, not retries. Three covers the transient 503s ADR-0002 saw
    /// without leaving a reviewer waiting through a real outage.
    /// </summary>
    public int MaximumAttempts { get; init; } = 3;

    public TimeSpan InitialBackoff { get; init; } = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// How long a search's results are reused. Long enough that going back to
    /// correct a choice is instant; short enough that it is not a stale index.
    /// </summary>
    public TimeSpan CacheDuration { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>How many candidates a search asks the catalogue for.</summary>
    public int SearchLimit { get; init; } = 25;
}
