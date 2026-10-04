using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Data;
using Ambrosia.Api.Models;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// The catalogue, replaced. Continuous integration must never contact
/// MusicBrainz: a suite that depends on a service failing one call in four is a
/// suite that fails at random, and a randomly failing suite destroys exactly the
/// trust that makes unattended changes safe to merge. ADR-0009.
///
/// It answers from the fixture Projects, so a test can search for something it
/// already knows the shape of, and can be told to fail every call, which is how
/// an outage is put in front of the application.
/// </summary>
public sealed class FakeCatalog : IProjectCatalog
{
    public static IReadOnlyList<ProjectCandidate> FixtureCandidates { get; } =
    [
        .. FixtureData.Projects.Select(project => new ProjectCandidate
        {
            MusicBrainzId = project.MusicBrainzId,
            Artist = project.Artist,
            Title = project.Title,
            PrimaryType = project.PrimaryType,
            SecondaryTypes = project.SecondaryTypes,
            FirstReleaseDate = project.FirstReleaseDate,
            Genres = project.Genres,
            Score = 100,
        }),
    ];

    /// <summary>Something no fixture Project exists for, so saving has to make one.</summary>
    public static ProjectCandidate Unreviewed { get; } = new()
    {
        MusicBrainzId = Guid.Parse("1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d"),
        Artist = "Portishead",
        Title = "Dummy",
        PrimaryType = "Album",
        FirstReleaseDate = "1994-08-22",
        Genres = ["trip hop"],
        Score = 98,
    };

    public List<ProjectCandidate> Candidates { get; init; } = [.. FixtureCandidates, Unreviewed];

    /// <summary>Every call fails, the way an upstream outage looks from here.</summary>
    public bool Failing { get; set; }

    public Task<Result<IReadOnlyList<ProjectCandidate>>> SearchAsync(
        string query,
        CancellationToken cancellationToken)
    {
        if (Failing)
        {
            return Task.FromResult(Result<IReadOnlyList<ProjectCandidate>>.Failure(CatalogErrors.Unavailable));
        }

        IReadOnlyList<ProjectCandidate> matching =
        [
            .. Candidates.Where(candidate =>
                $"{candidate.Artist} {candidate.Title}".Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)),
        ];

        return Task.FromResult(Result<IReadOnlyList<ProjectCandidate>>.Success(matching));
    }

    public Task<Result<ProjectCandidate?>> LookupAsync(Guid musicBrainzId, CancellationToken cancellationToken) =>
        Task.FromResult(Failing
            ? Result<ProjectCandidate?>.Failure(CatalogErrors.Unavailable)
            : Result<ProjectCandidate?>.Success(
                Candidates.FirstOrDefault(candidate => candidate.MusicBrainzId == musicBrainzId)));
}

/// <summary>
/// The artwork service, replaced. Separate from <see cref="FakeCatalog"/> for
/// the reason the interfaces are separate: a test has to be able to fail one
/// without the other, which is the whole claim ADR-0009 makes about them.
/// </summary>
public sealed class FakeCoverArtSource : ICoverArtSource
{
    /// <summary>What the archive holds, by identifier. Anything else has no art.</summary>
    public Dictionary<Guid, string> Art { get; init; } = [];

    public bool Failing { get; set; }

    public Task<Result<string?>> FrontCoverUrlAsync(Guid musicBrainzId, CancellationToken cancellationToken) =>
        Task.FromResult(Failing
            ? Result<string?>.Failure(CoverArtErrors.Unavailable)
            : Result<string?>.Success(GuessFrontCoverUrl(musicBrainzId)));

    /// <summary>Unaffected by <see cref="Failing"/>: a guess makes no request, so has nothing to fail.</summary>
    public string? GuessFrontCoverUrl(Guid musicBrainzId) => Art.TryGetValue(musicBrainzId, out var url) ? url : null;
}
