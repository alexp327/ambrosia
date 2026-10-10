using Ambrosia.Api.Models;

namespace Ambrosia.Api.Features.Projects;

/// <summary>
/// The picked candidate, exactly as the chooser had it, sent with the Review or
/// Backlog Entry that makes it a Project. Sent by the client rather than looked
/// up again, because ADR-0002 says the catalogue is read at search time only:
/// saving must not be able to fail because somebody else's service is down.
///
/// There is no way to reach this with metadata a person typed — a search is the
/// only thing that produces a candidate, and a MusicBrainz identifier is
/// mandatory (ADR-0001).
/// </summary>
public sealed record PickedCandidate(
    Guid MusicBrainzId,
    string Artist,
    string Title,
    string? PrimaryType,
    IReadOnlyList<string>? SecondaryTypes,
    string? FirstReleaseDate,
    IReadOnlyList<string>? Genres)
{
    public ProjectCandidate ToCandidate() => new()
    {
        MusicBrainzId = MusicBrainzId,
        Artist = Artist,
        Title = Title,
        PrimaryType = PrimaryType,
        SecondaryTypes = SecondaryTypes ?? [],
        FirstReleaseDate = FirstReleaseDate,
        Genres = Genres ?? [],
    };
}
