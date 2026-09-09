namespace Ambrosia.Api.Abstractions;

/// <summary>
/// The failures <see cref="ICoverArtSource"/> is allowed to return. Separate
/// from <see cref="CatalogErrors"/> for the same reason the interfaces are
/// separate: the two services fail independently, and a caller must be able to
/// tell which one did.
/// </summary>
public static class CoverArtErrors
{
    public static readonly Error Unavailable = Error.Unavailable(
        "cover_art.unavailable",
        "Cover art could not be fetched.");
}
