using Ambrosia.Api.Features.Projects;
using Ambrosia.Api.Models;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// How a Review is sent, with its Project embedded. Shared by every Review use
/// case rather than repeated in each: four identical records would be four
/// places for the contract to drift.
/// </summary>
public sealed record ReviewResponse(
    Guid Id,
    int Rating,
    string Notes,
    string Highlights,
    string Recommender,
    DateOnly DateReviewed,
    bool OwnedPhysically,
    bool NeedsReduxReview,
    ProjectResponse Project)
{
    /// <summary>
    /// The Project is passed in rather than read off the Review, because the
    /// write paths hold it separately: a Review being created has no loaded
    /// navigation, and attaching one would ask EF to insert the Project again.
    /// </summary>
    public static ReviewResponse From(Review review, Project project) => new(
        review.Id,
        review.Rating,
        review.Notes,
        review.Highlights,
        review.Recommender,
        review.DateReviewed,
        review.OwnedPhysically,
        review.NeedsReduxReview,
        ProjectResponse.From(project));

    public static ReviewResponse From(Review review) => From(review, review.Project);
}
