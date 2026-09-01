namespace Ambrosia.Api.Projects;

/// <summary>
/// Collapses MusicBrainz's classification — a primary type plus zero or more
/// secondary types — into the single word a reviewer thinks in. Derived on
/// every read rather than stored: storing the collapsed value would discard
/// information that could not be recovered without re-fetching the Project.
/// </summary>
public static class DisplayType
{
    private const string Mixtape = "Mixtape";

    /// <summary>
    /// Mixtape wins over the primary type, because a release-group MusicBrainz
    /// classifies as an album with a mixtape secondary type is, to a reviewer,
    /// a mixtape. Otherwise the primary type stands as MusicBrainz supplied it,
    /// which may be nothing at all.
    /// </summary>
    public static string? For(string? primaryType, IEnumerable<string> secondaryTypes) =>
        secondaryTypes.Any(type => string.Equals(type, Mixtape, StringComparison.OrdinalIgnoreCase))
            ? Mixtape
            : primaryType;
}
