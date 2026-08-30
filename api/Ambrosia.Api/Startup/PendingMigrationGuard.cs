using Ambrosia.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Ambrosia.Api.Startup;

/// <summary>
/// Refuses to start the API when the database is behind the migrations the
/// build expects. Migrations are the migrator's job; an API that quietly serves
/// requests against an older schema is the failure this guards against.
/// </summary>
public sealed class PendingMigrationGuard(IServiceScopeFactory scopeFactory) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AmbrosiaDbContext>();

        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToArray();

        if (pending.Length > 0)
        {
            throw new InvalidOperationException(
                $"Refusing to start: {pending.Length} pending migration(s) have not been applied " +
                $"({string.Join(", ", pending)}). Run the migrator before starting the API.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
