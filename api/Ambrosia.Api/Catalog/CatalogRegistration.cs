using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;

namespace Ambrosia.Api.Catalog;

/// <summary>
/// Wires up the two outbound services. Both are behind interfaces, so this file
/// is the only place that decides which implementation answers — the swap
/// ADR-0002 promised is these few lines and no migration.
/// </summary>
public static class CatalogRegistration
{
    public static IServiceCollection AddCatalog(this IServiceCollection services, CatalogOptions options)
    {
        services.AddSingleton(options);

        // Repeating a search must not spend a request against a service that
        // publishes a rate limit.
        services.AddMemoryCache();

        if (string.Equals(options.Source, CatalogOptions.FixtureSource, StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IProjectCatalog, FixtureCatalog>();
            services.AddSingleton<ICoverArtSource, FixtureCoverArtSource>();

            return services;
        }

        Configure(services.AddHttpClient<IProjectCatalog, MusicBrainzCatalog>(client =>
            {
                client.BaseAddress = options.MusicBrainzBaseAddress;
                Identify(client, options);
            }), options);

        Configure(services.AddHttpClient<ICoverArtSource, CoverArtArchiveSource>(client =>
            {
                client.BaseAddress = options.CoverArtBaseAddress;
                Identify(client, options);
            }), options);

        return services;
    }

    /// <summary>
    /// Retry outside pacing, so every attempt — not just the first — is paced.
    /// Both are handlers rather than something the implementations call, so
    /// neither can forget them.
    /// </summary>
    private static void Configure(IHttpClientBuilder builder, CatalogOptions options) => builder
        .AddHttpMessageHandler(() => new RetryingHandler(options.MaximumAttempts, options.InitialBackoff))
        .AddHttpMessageHandler(() => new PacingHandler(options.MinimumRequestInterval))
        // The pacer's state is the handler's state, so recycling the pipeline
        // would let a burst through. DNS changes are handled by the connection
        // lifetime below instead, which is what the recycling was for.
        .SetHandlerLifetime(Timeout.InfiniteTimeSpan)
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        });

    /// <summary>
    /// MusicBrainz asks applications to say who they are and how to reach them,
    /// and blocks the ones that do not. Being a good citizen of a free service
    /// is a requirement, not a courtesy.
    /// </summary>
    private static void Identify(HttpClient client, CatalogOptions options)
    {
        client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        client.Timeout = TimeSpan.FromSeconds(10);
    }
}
