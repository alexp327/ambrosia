using Ambrosia.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Ambrosia.Api.Startup;

/// <summary>
/// The migrator is this same image with a different entrypoint: it applies
/// every pending migration, exits zero, and exits non-zero if anything fails,
/// so a schema failure surfaces as a named failing step rather than an API that
/// crash-loops.
/// </summary>
public static class MigratorEntrypoint
{
    public const string MigrateFlag = "--migrate";

    public static bool IsRequested(string[] args) => args.Contains(MigrateFlag);

    /// <summary>Set on staging so its otherwise empty database renders something.</summary>
    public const string SeedFixturesVariable = "AMBROSIA_SEED_FIXTURES";

    public static bool SeedFixturesRequested(IConfiguration configuration) =>
        string.Equals(configuration[SeedFixturesVariable], "true", StringComparison.OrdinalIgnoreCase);

    public static async Task<int> RunAsync(
        string connectionString,
        ILogger logger,
        bool seedFixtures = false,
        Guid? fixtureUserId = null)
    {
        try
        {
            var options = new DbContextOptionsBuilder<AmbrosiaDbContext>()
                .UseNpgsql(connectionString)
                .Options;

            await using var db = new AmbrosiaDbContext(options);

            var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
            logger.LogInformation("Applying {Count} pending migration(s).", pending.Length);

            await db.Database.MigrateAsync();

            logger.LogInformation("Migrations applied.");

            if (seedFixtures)
            {
                await SeedFixturesAsync(db, logger, fixtureUserId ?? throw new InvalidOperationException(
                    "Seeding fixtures needs the configured user identifier; none was supplied."));
            }

            return 0;
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "Migrations failed.");
            return 1;
        }
    }

    private static async Task SeedFixturesAsync(AmbrosiaDbContext db, ILogger logger, Guid userId)
    {
        var existingProjects = await db.Projects.Select(p => p.Id).ToListAsync();
        var missingProjects = FixtureData.Projects.Where(p => !existingProjects.Contains(p.Id)).ToArray();

        var reviews = FixtureData.ReviewsFor(userId);
        var existingReviews = await db.Reviews.Select(r => r.Id).ToListAsync();
        var missingReviews = reviews.Where(r => !existingReviews.Contains(r.Id)).ToArray();

        if (missingProjects.Length == 0 && missingReviews.Length == 0)
        {
            logger.LogInformation("Fixtures already present.");
            return;
        }

        db.Projects.AddRange(missingProjects);
        db.Reviews.AddRange(missingReviews);
        await db.SaveChangesAsync();
        logger.LogInformation(
            "Seeded {Projects} fixture Project(s) and {Reviews} fixture Review(s).",
            missingProjects.Length,
            missingReviews.Length);
    }
}
