using Ambrosia.Api.Models;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// The body of a create-Review request, built from a candidate the way the New
/// Review screen builds it: the picked candidate travels with the Review, so
/// saving never has to ask the catalogue anything. ADR-0002.
/// </summary>
public static class NewReview
{
    public static object Of(
        ProjectCandidate candidate,
        int rating = 8,
        string recommender = "A friend",
        string dateReviewed = "2026-03-04",
        bool ownedPhysically = true,
        string? dateRecommended = null,
        bool removeFromBacklog = false) => new
        {
            project = Project(candidate),
            rating,
            notes = "Everything I thought about it.",
            highlights = "The closing track",
            recommender,
            dateReviewed,
            ownedPhysically,
            dateRecommended,
            removeFromBacklog,
        };

    public static object Project(ProjectCandidate candidate) => new
    {
        musicBrainzId = candidate.MusicBrainzId,
        artist = candidate.Artist,
        title = candidate.Title,
        primaryType = candidate.PrimaryType,
        secondaryTypes = candidate.SecondaryTypes,
        firstReleaseDate = candidate.FirstReleaseDate,
        genres = candidate.Genres,
    };
}
