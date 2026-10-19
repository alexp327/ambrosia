namespace Ambrosia.Api.Configuration;

/// <summary>
/// The single-user identity, until there is sign-in. There is no
/// authentication: Caddy's basic auth is the entire access control mechanism,
/// and the user identifier arrives from configuration instead of a session.
/// Handlers never read it; they ask <see cref="Abstractions.ICurrentUser"/>.
/// </summary>
public sealed class AmbrosiaOptions
{
    public const string SectionName = "Ambrosia";

    public required Guid UserId { get; init; }
}
