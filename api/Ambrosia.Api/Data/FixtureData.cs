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
            MusicBrainzId = Guid.Parse("f5093c06-23e3-404f-aeaa-40f72885ee3a"),
            Artist = "Fixture Artist",
            Title = "Fixture Album",
            PrimaryType = "Album",
            SecondaryTypes = [],
            FirstReleaseDate = "1994-09-13",
            Genres = ["hip hop"],
            // Cover art is fetched by the catalogue spec; a fixture carries a
            // URL so staging shows a row with art next to rows without.
            CoverArtUrl = "https://coverartarchive.org/release-group/f5093c06-23e3-404f-aeaa-40f72885ee3a/front-250",
        },
        new()
        {
            Id = Guid.Parse("9a1e5b4d-2c3f-4d7e-8b81-1d2c3e4f5a61"),
            MusicBrainzId = Guid.Parse("0b0a2c1d-3e4f-4a5b-8c6d-7e8f9a0b1c2d"),
            Artist = "Fixture Artist",
            Title = "Fixture Mixtape",
            PrimaryType = "Album",
            SecondaryTypes = ["Mixtape"],
            FirstReleaseDate = "2012",
            Genres = ["hip hop", "soul"],
        },
        // No cover art and no release date: the shape a row has to survive.
        new()
        {
            Id = Guid.Parse("ab2c6d5e-3d40-4e8f-9c92-2e3d4f5a6b72"),
            MusicBrainzId = Guid.Parse("1c2d3e4f-5a6b-4c7d-8e9f-0a1b2c3d4e5f"),
            Artist = "Another Fixture Artist",
            Title = "Fixture EP",
            PrimaryType = "EP",
            SecondaryTypes = [],
            FirstReleaseDate = null,
            Genres = [],
        },
    ];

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
