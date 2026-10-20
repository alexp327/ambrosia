namespace Ambrosia.Api.Abstractions;

/// <summary>
/// The User a request acts for, as its sign-in token names them. Handlers see
/// the User's Guid and never the identity provider's ID, so changing providers
/// changes how this is resolved and not any handler that uses it (ADR-0014).
/// Scoped, because it is a fact about one request.
/// </summary>
public interface ICurrentUser
{
    Guid Id { get; }
}
