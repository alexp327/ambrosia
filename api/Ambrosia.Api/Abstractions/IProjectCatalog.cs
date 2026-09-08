using Ambrosia.Api.Models;

namespace Ambrosia.Api.Abstractions;

/// <summary>
/// Where Projects come from. The one place in the application that knows a
/// catalogue exists at all: everything above it deals in
/// <see cref="ProjectCandidate"/>, so swapping the web API for a local database
/// dump is a registration change and no migration. ADR-0002.
///
/// The catalogue is read at search time only. Nothing that renders a page may
/// call it, which is what keeps the app usable while it is down.
/// </summary>
public interface IProjectCatalog
{
    /// <summary>
    /// Free text — artist, title, or both — as a reviewer would type it. An
    /// upstream outage is an expected failure here, not an exception: it is
    /// frequent enough to be part of the contract. ADR-0002, ADR-0008.
    /// </summary>
    Task<Result<IReadOnlyList<ProjectCandidate>>> SearchAsync(
        string query,
        CancellationToken cancellationToken);

    /// <summary>
    /// The candidate behind an identifier a person supplied by hand. Success
    /// with <c>null</c> means the catalogue has no such release-group, which is
    /// a typo rather than a failure.
    /// </summary>
    Task<Result<ProjectCandidate?>> LookupAsync(
        Guid musicBrainzId,
        CancellationToken cancellationToken);
}
