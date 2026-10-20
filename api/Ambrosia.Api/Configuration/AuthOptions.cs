namespace Ambrosia.Api.Configuration;

/// <summary>
/// Whose tokens the API trusts. Kept provider-neutral on purpose: switching
/// identity providers changes this value and the users table's external key,
/// nothing else (ADR-0014). For Clerk it is the instance's Frontend API URL,
/// which is both the tokens' issuer and where their signing keys are published.
/// </summary>
public sealed class AuthOptions
{
    public const string SectionName = "Ambrosia:Auth";

    /// <summary>Without a trailing slash, because it is compared to the tokens' issuer as-is.</summary>
    public required string Authority { get; init; }
}
