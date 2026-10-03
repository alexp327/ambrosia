namespace Ambrosia.Api.Abstractions;

/// <summary>
/// Where a Project's artwork comes from, keyed by the identifier every Project
/// already carries (ADR-0001). Separate from <see cref="IProjectCatalog"/> on
/// purpose: it is a different service with different failure modes, and coupling
/// them would make an artwork outage look like a metadata outage.
///
/// Artwork is decoration. Every caller must treat a failure here as "no art",
/// never as a reason to fail what the reviewer actually asked for.
/// </summary>
public interface ICoverArtSource
{
    /// <summary>
    /// The front cover's URL, or success with <c>null</c> where the release-group
    /// has no art — the ordinary state of an obscure release, not a failure.
    /// </summary>
    Task<Result<string?>> FrontCoverUrlAsync(Guid musicBrainzId, CancellationToken cancellationToken);

    /// <summary>
    /// Where the front cover would be, worked out without asking: a search
    /// returns twenty-five candidates, and looking each up would spend
    /// twenty-five requests against a rate-limited service before the reviewer
    /// saw anything. The URL may lead nowhere, so the browser has to fall back
    /// to "no art" when it does; <c>null</c> where it is known there is none.
    /// </summary>
    string? GuessFrontCoverUrl(Guid musicBrainzId);
}
