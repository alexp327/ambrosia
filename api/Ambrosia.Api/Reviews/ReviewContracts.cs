using Ambrosia.Api.Data;
using Ambrosia.Api.Projects;

namespace Ambrosia.Api.Reviews;

/// <summary>
/// The Project data a Review is read with. Embedded in every Review response:
/// the list screen needs artist, title and year on every row and must not make
/// one request per row.
/// </summary>
public sealed record ProjectResponse(
    Guid Id,
    string MusicBrainzId,
    string ArtistCredit,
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
        project.ArtistCredit,
        project.Title,
        DisplayType.For(project.PrimaryType, project.SecondaryTypes),
        project.PrimaryType,
        project.SecondaryTypes,
        project.FirstReleaseDate,
        project.Genres,
        project.CoverArtUrl);
}

public sealed record ReviewResponse(
    Guid Id,
    int Rating,
    string Notes,
    string Highlights,
    string Recommender,
    DateOnly DateReviewed,
    bool OwnsVinyl,
    bool NeedsReduxReview,
    ProjectResponse Project);

/// <summary>
/// A partial update: a field left out is a field left alone. Free text is
/// cleared by sending an empty string rather than a null, which keeps "not
/// supplied" and "cleared" apart without a wrapper type on every property.
/// </summary>
public sealed record UpdateReviewRequest(
    int? Rating,
    string? Notes,
    string? Highlights,
    string? Recommender,
    DateOnly? DateReviewed,
    bool? OwnsVinyl,
    bool? NeedsReduxReview);

/// <summary>
/// A new Review against a Project that already exists. There is no way to
/// create a Project here: its MusicBrainz identifier is mandatory (ADR-0001)
/// and the catalogue that supplies one is the next spec.
/// </summary>
public sealed record CreateReviewRequest(
    Guid ProjectId,
    int Rating,
    string? Notes,
    string? Highlights,
    string? Recommender,
    DateOnly DateReviewed,
    bool OwnsVinyl,
    bool NeedsReduxReview);

/// <summary>
/// The answer to "you have already reviewed this". It names the existing
/// Review so the client can take the reviewer there rather than showing them
/// a dead end.
/// </summary>
public sealed record AlreadyReviewedResponse(Guid ExistingReviewId, string Detail);
