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
    /// The longest a search takes to answer or fail, every attempt and every
    /// wait between them included. Eight seconds is about as long as somebody
    /// watches "Searching…" before assuming it is stuck, and it leaves room for
    /// <see cref="MusicBrainzAttempts"/>: five failures at about half a second
    /// each, a second apart, take six and a half. Only this application retries;
    /// the browser doesn't, or this would not be the limit. ADR-0002.
    /// </summary>
    public TimeSpan SearchTimeLimit { get; init; } = TimeSpan.FromSeconds(8);

    /// <summary>
    /// Total tries, not retries, one <see cref="MinimumRequestInterval"/> apart.
    /// Half of MusicBrainz's answers were 503s when last measured, in runs of up
    /// to four, so the fifth try is often the one that answers. ADR-0002.
    /// </summary>
    public int MusicBrainzAttempts { get; init; } = 5;

    /// <summary>
    /// Total tries, not retries. Fewer than a search gets: a missing cover is
    /// not a failure, and saving a Review waits on this.
    /// </summary>
    public int CoverArtAttempts { get; init; } = 3;

    /// <summary>The wait before the second try, doubled before each one after.</summary>
    public TimeSpan CoverArtInitialBackoff { get; init; } = TimeSpan.FromMilliseconds(500);

    public TimeSpan CoverArtTimeLimit { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How long a search's results are reused. Long enough that going back to
    /// correct a choice is instant; short enough that it is not a stale index.
    /// </summary>
    public TimeSpan CacheDuration { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// How many candidates a search asks the catalogue for, to pick the best
    /// from. The most MusicBrainz sends at once, and still one request: with 25,
    /// the album meant was sometimes not among them.
    /// </summary>
    public int SearchPoolSize { get; init; } = 100;

    /// <summary>How many candidates a search returns, once the best come first.</summary>
    public int SearchLimit { get; init; } = 25;
}
