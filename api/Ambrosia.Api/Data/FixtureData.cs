namespace Ambrosia.Api.Data;

/// <summary>
/// A handful of rows so staging pages render something. Staging exists to
/// answer "does this look right on my phone", which fixtures answer; copying
/// production data is deliberately rejected.
///
/// Projects are constructed directly here because this spec has no creation
/// path for them: a MusicBrainz identifier is mandatory (ADR-0001) and the
/// catalogue that supplies one is the next spec.
/// </summary>
public static class FixtureData
{
    public static IReadOnlyList<Project> Projects { get; } =
    [
        new()
        {
            Id = Guid.Parse("8f0d4a3c-1b2e-4c6d-9a70-0c1b2d3e4f50"),
            MusicBrainzId = Guid.Parse("28298e2c-4d70-3eed-a0f5-a3280c662b3d"),
            Artist = "Nas",
            Title = "Illmatic",
            PrimaryType = "Album",
            SecondaryTypes = [],
            FirstReleaseDate = "1994-04-15",
            Genres = ["hip hop", "east coast hip hop"],
            // Real release-groups, so the Cover Art Archive actually answers and
            // staging shows a row with art rather than a grey tile. Fetching art
            // is the catalogue spec's job; this is the URL shape it will store.
            CoverArtUrl = CoverArt("28298e2c-4d70-3eed-a0f5-a3280c662b3d"),
        },
        new()
        {
            Id = Guid.Parse("9a1e5b4d-2c3f-4d7e-8b81-1d2c3e4f5a61"),
            MusicBrainzId = Guid.Parse("02a9a0f7-8945-436f-8eca-144f94de1518"),
            Artist = "Chance the Rapper",
            Title = "Acid Rap",
            PrimaryType = "Album",
            // MusicBrainz's own value, which is not the word a reviewer uses:
            // this row is the one that proves the derivation displays "Mixtape".
            SecondaryTypes = ["Mixtape/Street"],
            FirstReleaseDate = "2013-04-30",
            Genres = ["hip hop"],
            CoverArtUrl = CoverArt("02a9a0f7-8945-436f-8eca-144f94de1518"),
        },
        // No cover art: the state every Project is in until the catalogue spec
        // fetches any, and the shape a row still has to render.
        new()
        {
            Id = Guid.Parse("ab2c6d5e-3d40-4e8f-9c92-2e3d4f5a6b72"),
            MusicBrainzId = Guid.Parse("99445a2b-578a-321e-851e-c6539bfbbd7f"),
            Artist = "Radiohead",
            Title = "My Iron Lung",
            PrimaryType = "EP",
            SecondaryTypes = [],
            FirstReleaseDate = null,
            Genres = [],
            CoverArtUrl = null,
        },
    ];

    /// <summary>
    /// The Cover Art Archive is keyed by MBID (ADR-0001), so a Project's art is
    /// addressable without storing anything else about it.
    /// </summary>
    private static string CoverArt(string musicBrainzId) =>
        $"https://coverartarchive.org/release-group/{musicBrainzId}/front-250";

    /// <summary>
    /// Reviews are stamped with the deployment's configured user identifier, so
    /// staging shows them rather than filtering them all out as someone else's.
    /// </summary>
    public static IReadOnlyList<Review> ReviewsFor(Guid userId) =>
    [
        new()
        {
            Id = Guid.Parse("c3d4e5f6-4a5b-4c6d-9e7f-3a4b5c6d7e83"),
            UserId = userId,
            ProjectId = Projects[0].Id,
            Rating = 9,
            Notes = "Fixture notes. Long enough to see how the detail screen wraps a paragraph of prose.",
            Highlights = "The one with the bassline",
            Recommender = "new release",
            DateReviewed = new DateOnly(2026, 1, 3),
            OwnsVinyl = true,
            NeedsReduxReview = false,
        },
        new()
        {
            Id = Guid.Parse("d4e5f6a7-5b6c-4d7e-8f90-4b5c6d7e8f94"),
            UserId = userId,
            ProjectId = Projects[1].Id,
            Rating = 6,
            Notes = "Fixture notes.",
            Highlights = string.Empty,
            Recommender = "A friend",
            DateReviewed = new DateOnly(2026, 1, 2),
            OwnsVinyl = false,
            NeedsReduxReview = true,
        },
        new()
        {
            Id = Guid.Parse("e5f6a7b8-6c7d-4e8f-9a01-5c6d7e8f9a05"),
            UserId = userId,
            ProjectId = Projects[2].Id,
            Rating = 4,
            Notes = string.Empty,
            Highlights = string.Empty,
            Recommender = string.Empty,
            DateReviewed = new DateOnly(2026, 1, 1),
            OwnsVinyl = false,
            NeedsReduxReview = false,
        },
    ];
}
