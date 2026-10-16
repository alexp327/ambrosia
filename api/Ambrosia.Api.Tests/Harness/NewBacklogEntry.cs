using Ambrosia.Api.Models;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// The body of an add-to-Backlog request, built from a candidate the way the
/// Search screen builds it: the picked candidate travels with the entry, as it
/// does with a Review. ADR-0002.
/// </summary>
public static class NewBacklogEntry
{
    /// <remarks>
    /// Priority and Date Recommended are left out unless given, as a client
    /// that never heard of them would.
    /// </remarks>
    public static object Of(
        ProjectCandidate candidate,
        string? recommender = null,
        bool? priority = null,
        string? dateRecommended = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["project"] = NewReview.Project(candidate),
            ["recommender"] = recommender,
        };

        if (priority is not null)
        {
            body["priority"] = priority;
        }

        if (dateRecommended is not null)
        {
            body["dateRecommended"] = dateRecommended;
        }

        return body;
    }
}
