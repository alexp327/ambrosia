using Ambrosia.Api.Abstractions;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// The failures more than one Review use case can return. A slice-local error
/// belongs in its use-case file; this is only what genuinely repeats.
/// </summary>
public static class ReviewErrors
{
    public static readonly Error NotFound =
        Error.NotFound("review.not_found", "No such review.");
}
