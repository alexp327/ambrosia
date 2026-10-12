using Ambrosia.Api.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// Boots the real application in-process and exercises it over real HTTP. This
/// is the primary test seam: everything below it is reached into only where an
/// ADR says so.
///
/// The two outbound services are always replaced, never merely defaulted: a run
/// of this suite must not be able to contact MusicBrainz even by accident.
/// ADR-0009.
/// </summary>
public sealed class AmbrosiaApiFactory(
    string? connectionString,
    string? userId,
    IProjectCatalog? catalog = null,
    ICoverArtSource? coverArt = null,
    TimeProvider? time = null) : WebApplicationFactory<Program>
{
    public static readonly string DefaultUserId = "3f1c1c0e-9d3a-4a5f-9a0f-9c3f5b1c2d44";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Ambrosia", connectionString);
        builder.UseSetting("Ambrosia:UserId", userId);
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IProjectCatalog>();
            services.RemoveAll<ICoverArtSource>();
            services.AddSingleton<IProjectCatalog>(catalog ?? new FakeCatalog());
            services.AddSingleton<ICoverArtSource>(coverArt ?? new FakeCoverArtSource());

            if (time is not null)
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(time);
            }
        });
    }
}
