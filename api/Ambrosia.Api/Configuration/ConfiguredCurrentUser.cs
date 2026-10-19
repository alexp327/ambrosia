using Ambrosia.Api.Abstractions;

namespace Ambrosia.Api.Configuration;

/// <summary>
/// The current User while there is no sign-in: every request acts for the one
/// User the deployment was configured with.
/// </summary>
public sealed class ConfiguredCurrentUser(AmbrosiaOptions options) : ICurrentUser
{
    public Guid Id => options.UserId;
}
