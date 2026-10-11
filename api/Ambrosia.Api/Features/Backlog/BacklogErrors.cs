using Ambrosia.Api.Abstractions;

namespace Ambrosia.Api.Features.Backlog;

/// <summary>
/// The failures more than one Backlog use case can return. A slice-local error
/// belongs in its use-case file; this is only what genuinely repeats.
/// </summary>
public static class BacklogErrors
{
    public static readonly Error NotFound =
        Error.NotFound("backlog.not_found", "That isn't in your Backlog.");
}
