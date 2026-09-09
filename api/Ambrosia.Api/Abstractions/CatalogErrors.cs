namespace Ambrosia.Api.Abstractions;

/// <summary>
/// The failures the catalogue contract is allowed to return. They live with the
/// interface rather than with a feature because they are part of what
/// <see cref="IProjectCatalog"/> promises: any implementation, web API or local
/// dump, fails in exactly these ways and no other. A caller that had to know
/// which implementation it held would be a seam that leaks.
/// </summary>
public static class CatalogErrors
{
    /// <summary>
    /// The service is not answering. Deliberately transient-sounding: it is what
    /// a reviewer sees, and ADR-0002 says the honest advice is to try again.
    /// </summary>
    public static readonly Error Unavailable = Error.Unavailable(
        "catalog.unavailable",
        "Search is unavailable right now. Your reviews are unaffected — try again in a moment.");
}
