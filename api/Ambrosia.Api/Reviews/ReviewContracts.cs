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
    string? PrimaryType,
    IReadOnlyList<string> SecondaryTypes,
    string? FirstReleaseDate,
    IReadOnlyList<string> Genres);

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
