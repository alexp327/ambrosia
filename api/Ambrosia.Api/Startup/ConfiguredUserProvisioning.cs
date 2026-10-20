using Ambrosia.Api.Configuration;
using Ambrosia.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Ambrosia.Api.Startup;

/// <summary>
/// Makes sure the configured User exists before the API serves anything, so a
/// fresh database works without seeding: every Review and Backlog Entry needs
/// its User's row (ADR-0014), and while there is no sign-in nothing else would
/// make it. Leaves an existing row alone, claimed or not.
///
/// Registered after <see cref="PendingMigrationGuard"/>, which hosted services
/// start in order of, so it never writes to a schema the guard would refuse.
/// </summary>
public sealed class ConfiguredUserProvisioning(
    IServiceScopeFactory scopeFactory,
    AmbrosiaOptions options,
    TimeProvider time) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AmbrosiaDbContext>();

        // In SQL rather than read-then-add, so two instances starting together
        // cannot both decide the row is missing.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO users (id, clerk_user_id, created_at)
            VALUES ({options.UserId}, NULL, {time.GetUtcNow()})
            ON CONFLICT (id) DO NOTHING
            """,
            cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
