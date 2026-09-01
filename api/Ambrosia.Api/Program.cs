using Ambrosia.Api.Configuration;
using Ambrosia.Api.Data;
using Ambrosia.Api.Projects;
using Ambrosia.Api.Reviews;
using Ambrosia.Api.Startup;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = AmbrosiaConfiguration.ReadConnectionString(builder.Configuration);

// Migrator mode shares the image but not the pipeline: no endpoints, no
// identity, and an exit code instead of a running server.
if (MigratorEntrypoint.IsRequested(args))
{
    using var migratorLoggerFactory = LoggerFactory.Create(logging => logging.AddConsole());
    var seedFixtures = MigratorEntrypoint.SeedFixturesRequested(builder.Configuration);

    return await MigratorEntrypoint.RunAsync(
        connectionString,
        migratorLoggerFactory.CreateLogger("Migrator"),
        seedFixtures,
        // Fixture Reviews belong to the deployment's user, or staging would
        // filter every one of them out as somebody else's.
        seedFixtures ? AmbrosiaConfiguration.ReadOptions(builder.Configuration).UserId : null);
}

builder.Services.AddSingleton(AmbrosiaConfiguration.ReadOptions(builder.Configuration));
builder.Services.AddDbContext<AmbrosiaDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddHealthChecks().AddDbContextCheck<AmbrosiaDbContext>();
builder.Services.AddHostedService<PendingMigrationGuard>();

var app = builder.Build();

// TLS is terminated by Caddy, the only service with published ports; the API
// only ever speaks plain HTTP on the compose network.
app.MapHealthChecks("/health");
// Also reachable through Caddy, which only proxies /api/* to this service.
app.MapHealthChecks("/api/health");

app.MapProjectEndpoints();
app.MapReviewEndpoints();

await app.RunAsync();
return 0;

public partial class Program;
