using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Data;
using Ambrosia.Api.Models;

namespace Ambrosia.Api.Catalog;

/// <summary>
/// A catalogue that answers from the fixtures, for the compose stack and the
/// browser journeys that drive it. They exist to prove this application's own
/// behaviour, and a dependency that fails one call in four (ADR-0002) would
/// make them fail at random — which is exactly the trust that makes unattended
/// changes safe to merge. ADR-0009.
///
/// Selected by configuration, never by an environment check: staging and
/// production run the same build, and which catalogue answers is a deployment
/// decision that has to be visible in the compose file.
/// </summary>
public sealed class FixtureCatalog : IProjectCatalog
{
    /// <summary>
    /// Every fixture Project, plus one release nothing has a Project for: a
    /// journey that only ever picks something already stored would never prove
    /// that saving creates one.
    /// </summary>
    private static readonly IReadOnlyList<ProjectCandidate> Candidates =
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
        new ProjectCandidate
        {
            // A fixture identifier rather than a real one: this release-group is
            // never looked up anywhere real, and pretending otherwise would put
            // an unverified fact in the source.
            MusicBrainzId = Guid.Parse("00000000-0000-4000-8000-00000000f1c7"),
            Artist = "Fixture Ensemble",
            Title = "Something Nobody Has Reviewed",
            PrimaryType = "Album",
            FirstReleaseDate = "2019-07-12",
            Genres = ["ambient"],
            Score = 100,
        },
    ];

    public Task<Result<IReadOnlyList<ProjectCandidate>>> SearchAsync(
        string query,
        CancellationToken cancellationToken)
    {
        var needle = query.Trim();

        IReadOnlyList<ProjectCandidate> matching = needle.Length == 0
            ? []
            : [.. Candidates.Where(candidate =>
                $"{candidate.Artist} {candidate.Title}".Contains(needle, StringComparison.OrdinalIgnoreCase))];

        return Task.FromResult(Result<IReadOnlyList<ProjectCandidate>>.Success(matching));
    }

    public Task<Result<ProjectCandidate?>> LookupAsync(
        Guid musicBrainzId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Result<ProjectCandidate?>.Success(
            Candidates.FirstOrDefault(candidate => candidate.MusicBrainzId == musicBrainzId)));
}
