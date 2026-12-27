using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Catalog;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Data;
using Ambrosia.Api.Dispatch;
using Ambrosia.Api.Features.Backlog;
using Ambrosia.Api.Features.Projects;
using Ambrosia.Api.Features.Reviews;
using Ambrosia.Api.Features.Stats;
using Ambrosia.Api.Repositories;
using Ambrosia.Api.Startup;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = AmbrosiaConfiguration.ReadConnectionString(builder.Configuration);

// Migrator and seed modes share the image but not the pipeline: no endpoints,
// no identity, and an exit code instead of a running server.
if (MigratorEntrypoint.IsRequested(args))
{
    using var migratorLoggerFactory = LoggerFactory.Create(logging => logging.AddConsole());

    return await MigratorEntrypoint.RunAsync(connectionString, migratorLoggerFactory.CreateLogger("Migrator"));
}

if (FixtureSeedEntrypoint.IsRequested(args))
{
    using var seedLoggerFactory = LoggerFactory.Create(logging => logging.AddConsole());

    return await FixtureSeedEntrypoint.RunAsync(
        connectionString,
        seedLoggerFactory.CreateLogger("FixtureSeed"),
        // Fixture Reviews belong to whoever will sign in to look at them, or
        // the app would filter every one of them out as somebody else's.
        FixtureSeedEntrypoint.ClerkUserIdFrom(args),
        TimeProvider.System,
        CancellationToken.None);
}

// Writing the contract boots the app to read its routes back, but serves
// nothing; the schema guard below is about serving, so it is left out of that
// run rather than made to reach a database that is not there.
var writingOpenApi = OpenApiEntrypoint.IsRequested(args);

// Traces, logs and metrics; exported only when an OTLP endpoint is configured.
// The console logger stays either way.
// ADR-0016.
builder.Services.AddAmbrosiaTelemetry(AmbrosiaConfiguration.ReadTelemetryOptions(builder.Configuration));

// Every endpoint but health needs a signed-in User, resolved per request from
// the token. ADR-0014.
builder.Services.AddAmbrosiaAuthentication(AmbrosiaConfiguration.ReadAuthOptions(builder.Configuration));
builder.Services.AddDbContext<AmbrosiaDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddHealthChecks().AddDbContextCheck<AmbrosiaDbContext>();
if (!writingOpenApi)
{
    builder.Services.AddHostedService<PendingMigrationGuard>();
}
else
{
    OpenApiEntrypoint.Configure(builder);
}

// Handlers and validators are found by scan; the repositories they read
// through are the only data access in the app. ADR-0006, ADR-0007.
builder.Services.AddDispatch();
builder.Services.AddScoped<IReviewRepository, ReviewRepository>();
builder.Services.AddScoped<IProjectRepository, ProjectRepository>();
builder.Services.AddScoped<IBacklogRepository, BacklogRepository>();

// The clock, injected rather than read, so what the server stamps on a write
// comes from one place.
builder.Services.AddSingleton(TimeProvider.System);

// The two outbound services, both behind interfaces the rest of the app sees
// instead of them. Read at search time only: nothing that renders a page
// touches either, which is what keeps reviews readable through an outage.
// ADR-0002.
builder.Services.AddCatalog(AmbrosiaConfiguration.ReadCatalogOptions(builder.Configuration));

// The contract the web app's types are generated from. Written to
// api/Ambrosia.Api/openapi.json at build and committed, so a change to an
// endpoint appears in a diff rather than at runtime.
builder.Services.AddAmbrosiaOpenApi();

var app = builder.Build();

app.UseAmbrosiaAuthentication();

app.MapOpenApi();

// TLS is terminated by Caddy, the only service with published ports; the API
// only ever speaks plain HTTP on the compose network. Health is the one thing
// answered without a token: compose and Caddy probe it, and neither signs in.
app.MapHealthChecks(HealthPaths.Direct).AllowAnonymous();
// Also reachable through Caddy, which only proxies /api/* to this service.
app.MapHealthChecks(HealthPaths.ThroughCaddy).AllowAnonymous();

// Explicit, one call per feature: the HTTP surface must be readable without
// running the app. ADR-0006.
app.MapProjectEndpoints();
app.MapReviewEndpoints();
app.MapBacklogEndpoints();
app.MapStatsEndpoints();

// The document is written from the mapped routes, so it has to be produced
// after every MapXEndpoints call above and before anything starts serving.
if (writingOpenApi)
{
    return await OpenApiEntrypoint.RunAsync(app, OpenApiEntrypoint.PathFrom(args));
}

await app.RunAsync();
return 0;

public partial class Program;
