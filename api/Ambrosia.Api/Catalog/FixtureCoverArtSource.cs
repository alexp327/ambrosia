using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Data;

namespace Ambrosia.Api.Catalog;

/// <summary>
/// The artwork half of <see cref="FixtureCatalog"/>: the URLs the fixture
/// Projects already carry, and nothing for anything else. Staging then shows
/// both states a row has to render — art, and no art — without either the
/// stack or its browser journeys reaching the internet.
/// </summary>
public sealed class FixtureCoverArtSource : ICoverArtSource
{
    public Task<Result<string?>> FrontCoverUrlAsync(
        Guid musicBrainzId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Result<string?>.Success(GuessFrontCoverUrl(musicBrainzId)));

    public string? GuessFrontCoverUrl(Guid musicBrainzId) => FixtureData.Projects
        .FirstOrDefault(project => project.MusicBrainzId == musicBrainzId)?.CoverArtUrl;
}
