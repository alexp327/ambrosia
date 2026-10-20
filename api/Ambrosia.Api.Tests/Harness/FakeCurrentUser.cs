using Ambrosia.Api.Abstractions;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>The handler seam's User: no token, no lookup, just the Guid.</summary>
public sealed class FakeCurrentUser(Guid id) : ICurrentUser
{
    public Guid Id => id;
}
