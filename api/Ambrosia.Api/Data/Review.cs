namespace Ambrosia.Api.Data;

/// <summary>
/// One person's recorded judgment of a Project — everything the user authors.
/// A user has at most one Review per Project: revisiting revises this row
/// rather than adding another, which is what the unique index enforces.
/// </summary>
public sealed class Review
{
    public Guid Id { get; init; }

    /// <summary>
    /// Never accepted from the client. It comes from configuration on every
    /// request, so introducing real users later changes where this value is
    /// read from rather than every query.
    /// </summary>
    public Guid UserId { get; init; }

    public Guid ProjectId { get; init; }

    public Project Project { get; init; } = null!;

    /// <summary>1–10 inclusive, enforced at the API and by a check constraint.</summary>
    public int Rating { get; set; }

    public string Notes { get; set; } = string.Empty;

    /// <summary>Standout tracks as prose. Never a relation to track entities.</summary>
    public string Highlights { get; set; } = string.Empty;

    /// <summary>
    /// Free text: a person, an occasion, or "new release". Never a foreign key
    /// — that is the social feature, and it is post-MVP.
    /// </summary>
    public string Recommender { get; set; } = string.Empty;

    public DateOnly DateReviewed { get; set; }

    public bool OwnsVinyl { get; set; }

    /// <summary>An intention to relisten, not a second Review.</summary>
    public bool NeedsReduxReview { get; set; }
}
