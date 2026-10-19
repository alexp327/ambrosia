namespace Ambrosia.Api.Abstractions;

/// <summary>
/// The User a request acts for. Handlers ask this rather than reading
/// configuration, so that moving the User from configuration to a sign-in token
/// changes where it comes from and not every handler that uses it. Scoped,
/// because once it comes from a token it is a fact about one request.
/// </summary>
public interface ICurrentUser
{
    Guid Id { get; }
}
