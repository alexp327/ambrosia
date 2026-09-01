using Ambrosia.Api.Configuration;
using Ambrosia.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Ambrosia.Api.Reviews;

/// <summary>
/// The REST surface over Reviews. Every query is scoped by the configured user
/// identifier, which is never accepted from the client — that way introducing
/// real users later changes where the identifier comes from, not every query.
/// </summary>
public static class ReviewEndpoints
{
    public static void MapReviewEndpoints(this WebApplication app)
    {
        // Deliberately unpaged: the whole list in one response, filtered in the
        // browser. At a few hundred Reviews the payload is small and every
        // alternative buys nothing until the app is in daily use.
        app.MapGet("/api/reviews", async (
            AmbrosiaDbContext db,
            AmbrosiaOptions options,
            CancellationToken cancellationToken) =>
        {
            var reviews = await db.Reviews
                .AsNoTracking()
                .Where(r => r.UserId == options.UserId)
                .Include(r => r.Project)
                .OrderByDescending(r => r.DateReviewed)
                .ToListAsync(cancellationToken);

            return reviews.Select(ToResponse);
        });
    }

    private static ReviewResponse ToResponse(Review review) => new(
        review.Id,
        review.Rating,
        review.Notes,
        review.Highlights,
        review.Recommender,
        review.DateReviewed,
        review.OwnsVinyl,
        review.NeedsReduxReview,
        new ProjectResponse(
            review.Project.Id,
            review.Project.MusicBrainzId,
            review.Project.ArtistCredit,
            review.Project.Title,
            review.Project.PrimaryType,
            review.Project.SecondaryTypes,
            review.Project.FirstReleaseDate,
            review.Project.Genres));
}
