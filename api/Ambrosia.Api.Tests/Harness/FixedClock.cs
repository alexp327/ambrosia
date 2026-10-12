namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// The server dates a Backlog Entry itself, so a test that needs entries added
/// on particular days sets the clock rather than writing the rows.
/// </summary>
public sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
