using Ambrosia.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Ambrosia.Api.Startup;

/// <summary>
/// The migrator is this same image with a different entrypoint: it applies
/// every pending migration, exits zero, and exits non-zero if anything fails,
/// so a schema failure surfaces as a named failing step rather than an API that
/// crash-loops. It migrates and nothing else; fixtures are
/// <see cref="FixtureSeedEntrypoint"/>'s, run by hand.
/// </summary>
public static class MigratorEntrypoint
{
    public const string MigrateFlag = "--migrate";

    public static bool IsRequested(string[] args) => args.Contains(MigrateFlag);

    public static async Task<int> RunAsync(string connectionString, ILogger logger)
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
            return 0;
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "Migrations failed.");
            return 1;
        }
    }
}
