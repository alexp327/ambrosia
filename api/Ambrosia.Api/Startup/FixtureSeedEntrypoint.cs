using Ambrosia.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Ambrosia.Api.Startup;

/// <summary>
/// Seeds the fixture rows into an already-migrated database and exits, sharing
/// this image the way the migrator does. It is run by hand when an environment
/// is new, never by a deploy: a database someone has used is theirs, and a
/// deploy that re-seeds it brings back every fixture they deleted. Keeping it
/// out of the migrator also keeps a fixture from ever stopping the API.
///
/// The fixtures go to the User a Clerk ID names, found or made exactly as a
/// first sign-in would make them, so whoever signs in as that ID sees them.
/// </summary>
public static class FixtureSeedEntrypoint
{
    public const string SeedFlag = "--seed-fixtures";

    public static bool IsRequested(string[] args) => args.Contains(SeedFlag);

    /// <summary>The Clerk ID is the argument after the flag.</summary>
    public static string ClerkUserIdFrom(string[] args) =>
        args.SkipWhile(arg => arg != SeedFlag).Skip(1).FirstOrDefault(arg => !arg.StartsWith('-'))
        ?? throw new InvalidOperationException(
            $"{SeedFlag} needs the Clerk user ID to seed the fixtures into, e.g. {SeedFlag} user_2abc.");

    public static async Task<int> RunAsync(
        string connectionString,
        ILogger logger,
        string clerkUserId,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        try
        {
            var options = new DbContextOptionsBuilder<AmbrosiaDbContext>()
                .UseNpgsql(connectionString)
                .Options;

            await using var db = new AmbrosiaDbContext(options);

            await SeedAsync(db, logger, clerkUserId, time, cancellationToken);
            return 0;
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "Seeding fixtures failed.");
            return 1;
        }
    }

    private static async Task SeedAsync(
        AmbrosiaDbContext db,
        ILogger logger,
        string clerkUserId,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        // The fixture Reviews' owner has to exist before they can, and on a
        // new environment nobody has signed in to make them yet.
        var userId = await UserProvisioning.FindOrCreateAsync(db, clerkUserId, time, cancellationToken);
        var existingProjects = await db.Projects.Select(p => p.Id).ToListAsync(cancellationToken);
        var missingProjects = FixtureData.Projects.Where(p => !existingProjects.Contains(p.Id)).ToArray();

        var reviews = FixtureData.ReviewsFor(userId);
        var existingReviews = await db.Reviews
            .Select(r => new { r.Id, r.UserId, r.ProjectId })
            .ToListAsync(cancellationToken);
        // A reviewer who deleted a fixture Review and reviewed the Project again
        // has said what that row should be. Its id is gone but its
        // (user, Project) pair is taken, and seeding must not argue with it.
        var missingReviews = reviews
            .Where(r => !existingReviews.Any(e =>
                e.Id == r.Id || (e.UserId == r.UserId && e.ProjectId == r.ProjectId)))
            .ToArray();

        if (missingProjects.Length == 0 && missingReviews.Length == 0)
        {
            logger.LogInformation("Fixtures already present.");
            return;
        }

        db.Projects.AddRange(missingProjects);
        db.Reviews.AddRange(missingReviews);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "Seeded {Projects} fixture Project(s) and {Reviews} fixture Review(s).",
            missingProjects.Length,
            missingReviews.Length);
    }
}
