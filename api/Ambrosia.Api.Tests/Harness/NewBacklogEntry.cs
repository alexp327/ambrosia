using Ambrosia.Api.Models;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// The body of an add-to-Backlog request, built from a candidate the way the
/// Search screen builds it: the picked candidate travels with the entry, as it
/// does with a Review. ADR-0002.
/// </summary>
public static class NewBacklogEntry
{
    /// <remarks>Priority is left out unless given, as a client that never heard of it would.</remarks>
    public static object Of(ProjectCandidate candidate, string? recommender = null, bool? priority = null) =>
        priority is null
            ? new { project = NewReview.Project(candidate), recommender }
            : new { project = NewReview.Project(candidate), recommender, priority };
}
