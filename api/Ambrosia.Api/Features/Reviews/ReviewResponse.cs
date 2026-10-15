using Ambrosia.Api.Features.Projects;
using Ambrosia.Api.Models;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// How a Review is sent, with its Project embedded. Shared by every Review use
/// case rather than repeated in each: four identical records would be four
/// places for the contract to drift.
///
/// <see cref="InBacklog"/> is whether the reviewer has the Project in their
/// Backlog — marked for a Redux Review. It is not the Review's to know
/// (ADR-0012), so every use case looks it up and passes it in.
/// </summary>
public sealed record ReviewResponse(
    Guid Id,
    int Rating,
    string Notes,
    string Highlights,
    string Recommender,
    DateOnly DateReviewed,
    bool OwnedPhysically,
    DateOnly? DateRecommended,
    bool InBacklog,
    ProjectResponse Project)
{
    /// <summary>
    /// The Project is passed in rather than read off the Review, because the
    /// write paths hold it separately: a Review being created has no loaded
    /// navigation, and attaching one would ask EF to insert the Project again.
    /// </summary>
    public static ReviewResponse From(Review review, Project project, bool inBacklog) => new(
        review.Id,
        review.Rating,
        review.Notes,
        review.Highlights,
        review.Recommender,
        review.DateReviewed,
        review.OwnedPhysically,
        review.DateRecommended,
        inBacklog,
        ProjectResponse.From(project));

    public static ReviewResponse From(Review review, bool inBacklog) => From(review, review.Project, inBacklog);
}
