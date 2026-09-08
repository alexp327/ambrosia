using Ambrosia.Api.Models;

namespace Ambrosia.Api.Features.Projects;

/// <summary>
/// How a Project is sent, both on its own and embedded in every Review: the
/// list screen needs artist, title and year on every row and must not make one
/// request per row. It lives with the Projects feature because it describes a
/// Project, and the Reviews slice reads it rather than defining a second one.
/// </summary>
public sealed record ProjectResponse(
    Guid Id,
    Guid MusicBrainzId,
    string Artist,
    string Title,
    // The single word a reviewer thinks in, derived from both raw MusicBrainz
    // values, which are sent alongside it.
    string? Type,
    string? PrimaryType,
    IReadOnlyList<string> SecondaryTypes,
    string? FirstReleaseDate,
    IReadOnlyList<string> Genres,
    string? CoverArtUrl)
{
    public static ProjectResponse From(Project project) => new(
        project.Id,
        project.MusicBrainzId,
        project.Artist,
        project.Title,
        project.DisplayType,
        project.PrimaryType,
        project.SecondaryTypes,
        project.FirstReleaseDate,
        project.Genres,
        project.CoverArtUrl);
}
