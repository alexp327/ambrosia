namespace Ambrosia.Import.Tests;

/// <summary>A clock that always says the same moment, so "the future" is a fixed day.</summary>
internal sealed class FixedTime(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
