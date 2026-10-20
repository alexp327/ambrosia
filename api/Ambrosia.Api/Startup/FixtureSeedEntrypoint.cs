using Ambrosia.Api.Data;
using Ambrosia.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Ambrosia.Api.Startup;

/// <summary>
/// Seeds the fixture rows into an already-migrated database and exits, sharing
/// this image the way the migrator does. It is run by hand when an environment
/// is new, never by a deploy: a database someone has used is theirs, and a
/// deploy that re-seeds it brings back every fixture they deleted. Keeping it
/// out of the migrator also keeps a fixture from ever stopping the API.
/// </summary>
public static class FixtureSeedEntrypoint
{
    public const string SeedFlag = "--seed-fixtures";

    public static bool IsRequested(string[] args) => args.Contains(SeedFlag);

    public static async Task<int> RunAsync(string connectionString, ILogger logger, Guid userId)
    {
        try
        {
            var options = new DbContextOptionsBuilder<AmbrosiaDbContext>()
                .UseNpgsql(connectionString)
                .Options;

            await using var db = new AmbrosiaDbContext(options);

            await SeedAsync(db, logger, userId);
            return 0;
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "Seeding fixtures failed.");
            return 1;
        }
    }

    private static async Task SeedAsync(AmbrosiaDbContext db, ILogger logger, Guid userId)
    {
        // The fixture Reviews' owner has to exist before they can, and on a
        // new environment nothing has made them yet.
        var userIsMissing = !await db.Users.AnyAsync(u => u.Id == userId);
        var existingProjects = await db.Projects.Select(p => p.Id).ToListAsync();
        var missingProjects = FixtureData.Projects.Where(p => !existingProjects.Contains(p.Id)).ToArray();

        var reviews = FixtureData.ReviewsFor(userId);
        var existingReviews = await db.Reviews
            .Select(r => new { r.Id, r.UserId, r.ProjectId })
            .ToListAsync();
        // A reviewer who deleted a fixture Review and reviewed the Project again
        // has said what that row should be. Its id is gone but its
        // (user, Project) pair is taken, and seeding must not argue with it.
        var missingReviews = reviews
            .Where(r => !existingReviews.Any(e =>
                e.Id == r.Id || (e.UserId == r.UserId && e.ProjectId == r.ProjectId)))
            .ToArray();

        if (!userIsMissing && missingProjects.Length == 0 && missingReviews.Length == 0)
        {
            logger.LogInformation("Fixtures already present.");
            return;
        }

        if (userIsMissing)
        {
            db.Users.Add(User.Create(userId, DateTimeOffset.UtcNow));
        }

        db.Projects.AddRange(missingProjects);
        db.Reviews.AddRange(missingReviews);
        await db.SaveChangesAsync();
        logger.LogInformation(
            "Seeded {Users} User(s), {Projects} fixture Project(s) and {Reviews} fixture Review(s).",
            userIsMissing ? 1 : 0,
            missingProjects.Length,
            missingReviews.Length);
    }
}
