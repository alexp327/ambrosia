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

        app.MapPost("/api/reviews", async (
            CreateReviewRequest request,
            AmbrosiaDbContext db,
            AmbrosiaOptions options,
            CancellationToken cancellationToken) =>
        {
            if (!RatingIsInRange(request.Rating))
            {
                return RatingOutOfRange(request.Rating);
            }

            var project = await db.Projects
                .SingleOrDefaultAsync(p => p.Id == request.ProjectId, cancellationToken);

            if (project is null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["projectId"] = ["No such project."],
                });
            }

            var existing = await db.Reviews.SingleOrDefaultAsync(
                r => r.UserId == options.UserId && r.ProjectId == request.ProjectId,
                cancellationToken);

            // One Review per Project per user: revisiting revises the existing
            // one, so a second is a conflict that names where to go instead.
            if (existing is not null)
            {
                return Results.Conflict(new AlreadyReviewedResponse(
                    existing.Id,
                    $"You have already reviewed {project.Title}."));
            }

            var review = new Review
            {
                Id = Guid.NewGuid(),
                // Never from the client: the identity is configuration.
                UserId = options.UserId,
                ProjectId = request.ProjectId,
                Rating = request.Rating,
                Notes = request.Notes ?? string.Empty,
                Highlights = request.Highlights ?? string.Empty,
                Recommender = request.Recommender ?? string.Empty,
                DateReviewed = request.DateReviewed,
                OwnsVinyl = request.OwnsVinyl,
                NeedsReduxReview = request.NeedsReduxReview,
                Project = project,
            };

            db.Reviews.Add(review);
            await db.SaveChangesAsync(cancellationToken);

            return Results.Created($"/api/reviews/{review.Id}", ToResponse(review));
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
        app.MapDelete("/api/reviews/{id:guid}", async (
            Guid id,
            AmbrosiaDbContext db,
            AmbrosiaOptions options,
            CancellationToken cancellationToken) =>
        {
            var review = await FindAsync(db, options, id, cancellationToken, tracked: true);

            if (review is null)
            {
                return Results.NotFound();
            }

            // Only the Review: a Project exists independently of whether anyone
            // has reviewed it.
            db.Reviews.Remove(review);
            await db.SaveChangesAsync(cancellationToken);

            return Results.NoContent();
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
