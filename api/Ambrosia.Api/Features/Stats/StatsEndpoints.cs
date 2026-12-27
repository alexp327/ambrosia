using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Dispatch;

namespace Ambrosia.Api.Features.Stats;

/// <summary>What the Stats screen reads: one answer for the whole page. ADR-0015.</summary>
public static class StatsEndpoints
{
    public static void MapStatsEndpoints(this WebApplication app)
    {
        app.MapGet("/api/stats", async (
                string? year,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(new GetStats(year), cancellationToken);

                return result.ToHttp(stats => Results.Ok(stats));
            })
            .WithName("GetStats")
            .Produces<StatsResponse>();
    }
}
