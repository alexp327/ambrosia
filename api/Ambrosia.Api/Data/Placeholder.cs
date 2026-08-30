namespace Ambrosia.Api.Data;

/// <summary>
/// A stand-in row so the plumbing has something to carry end to end: a real
/// migration, a real UUID primary key, and something for the SPA to render and
/// for staging fixtures to seed. It is not part of the domain model and should
/// be deleted by whichever spec introduces Project and Review.
/// </summary>
public sealed class Placeholder
{
    public Guid Id { get; init; }
    public required string Label { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
