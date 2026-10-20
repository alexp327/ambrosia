using Ambrosia.Api.Data;
using Ambrosia.Api.Models;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// What <c>CreateMigratedDatabaseAsync(seedFixtures: true)</c> puts in front of
/// <see cref="AmbrosiaApiFactory.DefaultClerkUserId"/>. Their ids and Projects
/// are fixed; the User they are stamped with is made when seeding runs, so the
/// Guid here is a stand-in that no test reads.
/// </summary>
public static class Seeded
{
    public static IReadOnlyList<Review> Reviews { get; } = FixtureData.ReviewsFor(Guid.Empty);
}
