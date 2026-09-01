namespace Ambrosia.Api.Data;

/// <summary>
/// A released body of recorded music, as MusicBrainz describes it. Every field
/// here is sourced and never authored by a user, which is why this spec has no
/// creation path: the MusicBrainz identifier is mandatory (ADR-0001), so
/// Projects arrive from tests and fixtures until the catalogue spec lands.
/// </summary>
public sealed class Project
{
    public Guid Id { get; init; }

    /// <summary>
    /// The release-group MBID: a UUID, non-null and unique, per ADR-0001.
    /// </summary>
    public required Guid MusicBrainzId { get; init; }

    /// <summary>The denormalised artist credit, as MusicBrainz renders it.</summary>
    public required string Artist { get; set; }

    public required string Title { get; set; }

    /// <summary>
    /// MusicBrainz's primary type ("Album", "EP", …). Nullable because a
    /// release-group is allowed to have none.
    /// </summary>
    public string? PrimaryType { get; set; }

    /// <summary>
    /// MusicBrainz's secondary types ("Mixtape", "Live", …). Stored raw
    /// alongside the primary type; the single word a reviewer sees is derived
    /// from both rather than stored collapsed.
    /// </summary>
    public List<string> SecondaryTypes { get; set; } = [];

    /// <summary>
    /// Text, not a date, because MusicBrainz release dates are partial: "1994",
    /// "1994-09", and "1994-09-13" are all valid and the precision is worth
    /// keeping. Parsing it into a date would invent a day we do not know.
    /// </summary>
    public string? FirstReleaseDate { get; set; }

    public List<string> Genres { get; set; } = [];

    /// <summary>
    /// Null until the catalogue spec fetches cover art. A row for a Project
    /// without one still has to render, so nothing may treat this as present.
    /// </summary>
    public string? CoverArtUrl { get; set; }
}
