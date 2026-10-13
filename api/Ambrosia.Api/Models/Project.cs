namespace Ambrosia.Api.Models;

/// <summary>
/// A released body of recorded music, as the catalogue describes it. Every field
/// here is sourced and never authored by a user, which is why the only way to
/// make one is <see cref="From"/>: a Project is a candidate a reviewer picked,
/// copied onto a row this application owns at the moment they reviewed it or
/// added it to their Backlog. It need not have a Review. ADR-0012.
/// </summary>
public sealed class Project
{
    /// <summary>
    /// EF materialises through this and writes the private setters directly.
    /// Everything else goes through <see cref="Create"/>.
    /// </summary>
    private Project()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>
    /// The release-group MBID: a UUID, non-null and unique, per ADR-0001.
    /// </summary>
    public Guid MusicBrainzId { get; private set; }

    /// <summary>The denormalised artist credit, as MusicBrainz renders it.</summary>
    public string Artist { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    /// <summary>
    /// MusicBrainz's primary type ("Album", "EP", …). Nullable because a
    /// release-group is allowed to have none.
    /// </summary>
    public string? PrimaryType { get; private set; }

    /// <summary>
    /// MusicBrainz's secondary types ("Mixtape", "Live", …). Stored raw
    /// alongside the primary type; the single word a reviewer sees is derived
    /// from both rather than stored collapsed.
    /// </summary>
    public List<string> SecondaryTypes { get; private set; } = [];

    /// <summary>
    /// Text, not a date, because MusicBrainz release dates are partial: "1994",
    /// "1994-09", and "1994-09-13" are all valid and the precision is worth
    /// keeping. Parsing it into a date would invent a day we do not know.
    /// </summary>
    public string? FirstReleaseDate { get; private set; }

    public List<string> Genres { get; private set; } = [];

    /// <summary>
    /// Null where the artwork service had nothing, or was down when this Project
    /// was saved. A row without one still has to render, so nothing may treat
    /// this as present.
    /// </summary>
    public string? CoverArtUrl { get; private set; }

    /// <summary>
    /// Every user's Reviews of it, so a list can ask whether a reviewer has one
    /// (the Backlog's "Reviewed") in the query rather than reading them all.
    /// Never loaded: nothing reads a Review through its Project. EF fills the
    /// field with any Review it is tracking alongside, so it has to take them.
    /// </summary>
    public IReadOnlyCollection<Review> Reviews => _reviews;

    private readonly List<Review> _reviews = [];

    /// <summary>
    /// Every user's Backlog Entries for it, so the Reviews list can ask whether
    /// a reviewer has it in their Backlog ("In Backlog") in the query: a join,
    /// not a column on Review (ADR-0012). Never loaded, for the reason
    /// <see cref="Reviews"/> gives.
    /// </summary>
    public IReadOnlyCollection<BacklogEntry> BacklogEntries => _backlogEntries;

    private readonly List<BacklogEntry> _backlogEntries = [];

    /// <summary>
    /// The single word a reviewer thinks in, derived rather than stored. Here
    /// rather than in the feature that renders it, because it is a rule about
    /// what a Project *is*.
    /// </summary>
    public string? DisplayType => Models.DisplayType.For(PrimaryType, SecondaryTypes);

    /// <summary>
    /// No <c>Result</c>: every value is sourced from MusicBrainz rather than
    /// authored, so there is no user input here that could be invalid. The one
    /// rule — an MBID is required — is carried by the parameter's type.
    /// </summary>
    public static Project Create(
        Guid id,
        Guid musicBrainzId,
        string artist,
        string title,
        string? primaryType,
        List<string> secondaryTypes,
        string? firstReleaseDate,
        List<string> genres,
        string? coverArtUrl) =>
        new()
        {
            Id = id,
            MusicBrainzId = musicBrainzId,
            Artist = artist,
            Title = title,
            PrimaryType = primaryType,
            SecondaryTypes = secondaryTypes,
            FirstReleaseDate = firstReleaseDate,
            Genres = genres,
            CoverArtUrl = coverArtUrl,
        };

    /// <summary>
    /// The denormalisation ADR-0002 is built on: the picked candidate's fields
    /// are copied here once, at save time, and every later read is served from
    /// this row. That is what makes reading and editing survive a catalogue
    /// outage.
    /// </summary>
    public static Project From(ProjectCandidate candidate, string? coverArtUrl) => Create(
        Guid.NewGuid(),
        candidate.MusicBrainzId,
        candidate.Artist,
        candidate.Title,
        candidate.PrimaryType,
        [.. candidate.SecondaryTypes],
        candidate.FirstReleaseDate,
        [.. candidate.Genres],
        coverArtUrl);
}
