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

        app.MapGet("/api/reviews/{id:guid}", async (
            Guid id,
            AmbrosiaDbContext db,
            AmbrosiaOptions options,
            CancellationToken cancellationToken) =>
        {
            var review = await FindAsync(db, options, id, cancellationToken);

            // Someone else's Review is not found rather than forbidden: this
            // API has no notion of another user to refuse on behalf of.
            return review is null
                ? Results.NotFound()
                : Results.Ok(ToResponse(review));
        });

        app.MapPatch("/api/reviews/{id:guid}", async (
            Guid id,
            UpdateReviewRequest request,
            AmbrosiaDbContext db,
            AmbrosiaOptions options,
            CancellationToken cancellationToken) =>
        {
            if (request.Rating is { } rating && !RatingIsInRange(rating))
            {
                return RatingOutOfRange(rating);
            }

            var review = await FindAsync(db, options, id, cancellationToken, tracked: true);

            if (review is null)
            {
                return Results.NotFound();
            }

            // Only what was supplied: a field left out is a field left alone.
            review.Rating = request.Rating ?? review.Rating;
            review.Notes = request.Notes ?? review.Notes;
            review.Highlights = request.Highlights ?? review.Highlights;
            review.Recommender = request.Recommender ?? review.Recommender;
            review.DateReviewed = request.DateReviewed ?? review.DateReviewed;
            review.OwnsVinyl = request.OwnsVinyl ?? review.OwnsVinyl;
            review.NeedsReduxReview = request.NeedsReduxReview ?? review.NeedsReduxReview;

            await db.SaveChangesAsync(cancellationToken);

            return Results.Ok(ToResponse(review));
        });
    }

    /// <summary>
    /// 1–10 inclusive, so ratings stay comparable. The database carries the
    /// same rule as a check constraint; this is the half that can explain
    /// itself to whoever typed the number.
    /// </summary>
    private static bool RatingIsInRange(int rating) => rating is >= 1 and <= 10;

    private static IResult RatingOutOfRange(int rating) => Results.ValidationProblem(
        new Dictionary<string, string[]>
        {
            ["rating"] = [$"A rating must be between 1 and 10; got {rating}."],
        });

    private static Task<Review?> FindAsync(
        AmbrosiaDbContext db,
        AmbrosiaOptions options,
        Guid id,
        CancellationToken cancellationToken,
        bool tracked = false) =>
        (tracked ? db.Reviews : db.Reviews.AsNoTracking())
            .Include(r => r.Project)
            .SingleOrDefaultAsync(r => r.Id == id && r.UserId == options.UserId, cancellationToken);

    private static ReviewResponse ToResponse(Review review) => new(
        review.Id,
        review.Rating,
        review.Notes,
        review.Highlights,
        review.Recommender,
        review.DateReviewed,
        review.OwnsVinyl,
        review.NeedsReduxReview,
        ProjectResponse.From(review.Project));
}
