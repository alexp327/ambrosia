using Ambrosia.Api.Models;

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
    /// <summary>
    /// New instances on every read. EF fixes a seeded Review onto its Project's
    /// <see cref="Project.Reviews"/>, so a shared instance would carry one
    /// database's Reviews into the next one seeded.
    /// </summary>
    public static IReadOnlyList<Project> Projects =>
    [
        Project.Create(
            Guid.Parse("8f0d4a3c-1b2e-4c6d-9a70-0c1b2d3e4f50"),
            Guid.Parse("28298e2c-4d70-3eed-a0f5-a3280c662b3d"),
            "Nas",
            "Illmatic",
            "Album",
            [],
            "1994-04-15",
            ["hip hop", "east coast hip hop"],
            // Real release-groups, so the Cover Art Archive actually answers and
            // staging shows a row with art rather than a grey tile. Fetching art
            // is the catalogue spec's job; this is the URL shape it will store.
            CoverArt("28298e2c-4d70-3eed-a0f5-a3280c662b3d")),
        Project.Create(
            Guid.Parse("9a1e5b4d-2c3f-4d7e-8b81-1d2c3e4f5a61"),
            Guid.Parse("02a9a0f7-8945-436f-8eca-144f94de1518"),
            "Chance the Rapper",
            "Acid Rap",
            "Album",
            // MusicBrainz's own value, which is not the word a reviewer uses:
            // this row is the one that proves the derivation displays "Mixtape".
            ["Mixtape/Street"],
            "2013-04-30",
            ["hip hop"],
            CoverArt("02a9a0f7-8945-436f-8eca-144f94de1518")),
        // No cover art: the state every Project is in until the catalogue spec
        // fetches any, and the shape a row still has to render.
        Project.Create(
            Guid.Parse("ab2c6d5e-3d40-4e8f-9c92-2e3d4f5a6b72"),
            Guid.Parse("99445a2b-578a-321e-851e-c6539bfbbd7f"),
            "Radiohead",
            "My Iron Lung",
            "EP",
            [],
            null,
            [],
            null),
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
    /// Every rating here is in range, so the factory cannot fail.
    /// </summary>
    public static IReadOnlyList<Review> ReviewsFor(Guid userId) =>
    [
        Review.Create(
            Guid.Parse("c3d4e5f6-4a5b-4c6d-9e7f-3a4b5c6d7e83"),
            userId,
            Projects[0].Id,
            9,
            "Fixture notes. Long enough to see how the detail screen wraps a paragraph of prose.",
            "The one with the bassline",
            "new release",
            new DateOnly(2026, 1, 3),
            true,
            false).Value,
        Review.Create(
            Guid.Parse("d4e5f6a7-5b6c-4d7e-8f90-4b5c6d7e8f94"),
            userId,
            Projects[1].Id,
            6,
            "Fixture notes.",
            string.Empty,
            "A friend",
            new DateOnly(2026, 1, 2),
            false,
            true).Value,
        Review.Create(
            Guid.Parse("e5f6a7b8-6c7d-4e8f-9a01-5c6d7e8f9a05"),
            userId,
            Projects[2].Id,
            4,
            string.Empty,
            string.Empty,
            string.Empty,
            new DateOnly(2026, 1, 1),
            false,
            false).Value,
    ];
}
