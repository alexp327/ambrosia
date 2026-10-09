using Ambrosia.Api.Abstractions;

namespace Ambrosia.Api.Models;

/// <summary>
/// One person's recorded judgment of a Project — everything the user authors.
/// A user has at most one Review per Project: revisiting revises this row
/// rather than adding another, which is what the unique index enforces.
///
/// Not a property bag: the rating rule is enforced here, so no code path can
/// construct or leave behind a Review that breaks it. ADR-0008.
/// </summary>
public sealed class Review
{
    /// <summary>
    /// EF materialises through this and writes the private setters directly.
    /// Everything else goes through <see cref="Create"/> and <see cref="Revise"/>.
    /// </summary>
    private Review()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>
    /// Never accepted from the client. It comes from configuration on every
    /// request, so introducing real users later changes where this value is
    /// read from rather than every query.
    /// </summary>
    public Guid UserId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// Populated by a read that asked for it, or by the factory below when the
    /// Project is new. Attaching an untracked Project that already exists would
    /// make EF try to insert it again, so it is set in that one case only.
    /// </summary>
    public Project Project { get; private set; } = null!;

    /// <summary>1–10 inclusive. See <see cref="RatingWithin"/>.</summary>
    public int Rating { get; private set; }

    public string Notes { get; private set; } = string.Empty;

    /// <summary>Standout tracks as prose. Never a relation to track entities.</summary>
    public string Highlights { get; private set; } = string.Empty;

    /// <summary>
    /// Free text: a person, an occasion, or "new release". Never a foreign key
    /// — that is the social feature, and it is post-MVP.
    /// </summary>
    public string Recommender { get; private set; } = string.Empty;

    public DateOnly DateReviewed { get; private set; }

    public bool OwnedPhysically { get; private set; }

    /// <summary>An intention to relisten, not a second Review.</summary>
    public bool NeedsReduxReview { get; private set; }

    public static Result<Review> Create(
        Guid id,
        Guid userId,
        Guid projectId,
        int rating,
        string? notes,
        string? highlights,
        string? recommender,
        DateOnly dateReviewed,
        bool ownedPhysically,
        bool needsReduxReview)
    {
        if (RatingOutOfRange(rating) is { } error)
        {
            return error;
        }

        return new Review
        {
            Id = id,
            UserId = userId,
            ProjectId = projectId,
            Rating = rating,
            Notes = notes ?? string.Empty,
            Highlights = highlights ?? string.Empty,
            Recommender = recommender ?? string.Empty,
            DateReviewed = dateReviewed,
            OwnedPhysically = ownedPhysically,
            NeedsReduxReview = needsReduxReview,
        };
    }

    /// <summary>
    /// A Review of a Project, given the Project itself.
    ///
    /// When the Project is new it rides along on the navigation, so that adding
    /// the Review inserts both in one write — ADR-0007 allows a command exactly
    /// one, and a Project with no Review is not a state this application has any
    /// way to reach. When it is not, only its identifier is taken: the row was
    /// read untracked, and attaching it would ask EF to insert it again.
    /// </summary>
    public static Result<Review> Create(
        Guid id,
        Guid userId,
        Project project,
        int rating,
        string? notes,
        string? highlights,
        string? recommender,
        DateOnly dateReviewed,
        bool ownedPhysically,
        bool needsReduxReview,
        bool projectIsNew)
    {
        var review = Create(
            id, userId, project.Id, rating, notes, highlights, recommender,
            dateReviewed, ownedPhysically, needsReduxReview);

        if (review.IsSuccess && projectIsNew)
        {
            review.Value.Project = project;
        }

        return review;
    }

    /// <summary>
    /// A partial revision: an argument left null is a field left alone. Nothing
    /// is written until every supplied value is accepted, so a rejected rating
    /// cannot leave half an edit behind.
    /// </summary>
    public Result<Review> Revise(
        int? rating,
        string? notes,
        string? highlights,
        string? recommender,
        DateOnly? dateReviewed,
        bool? ownedPhysically,
        bool? needsReduxReview)
    {
        if (rating is { } supplied && RatingOutOfRange(supplied) is { } error)
        {
            return error;
        }

        Rating = rating ?? Rating;
        Notes = notes ?? Notes;
        Highlights = highlights ?? Highlights;
        Recommender = recommender ?? Recommender;
        DateReviewed = dateReviewed ?? DateReviewed;
        OwnedPhysically = ownedPhysically ?? OwnedPhysically;
        NeedsReduxReview = needsReduxReview ?? NeedsReduxReview;

        return this;
    }

    /// <summary>
    /// 1–10 inclusive, so ratings stay comparable. The database carries the
    /// same rule as a check constraint; this is the half that can explain
    /// itself to whoever typed the number.
    /// </summary>
    private static Error? RatingOutOfRange(int rating) =>
        RatingWithin(rating)
            ? null
            : Error.Validation(
                "review.rating_out_of_range",
                $"A rating must be between 1 and 10; got {rating}.",
                "rating");

    public static bool RatingWithin(int rating) => rating is >= 1 and <= 10;
}
