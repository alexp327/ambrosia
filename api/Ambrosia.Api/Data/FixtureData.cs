namespace Ambrosia.Api.Data;

/// <summary>
/// A handful of rows so staging pages render something. Staging exists to
/// answer "does this look right on my phone", which fixtures answer; copying
/// production data is deliberately rejected.
/// </summary>
public static class FixtureData
{
    public static IReadOnlyList<Placeholder> Placeholders { get; } =
    [
        new()
        {
            Id = Guid.Parse("8f0d4a3c-1b2e-4c6d-9a70-0c1b2d3e4f50"),
            Label = "Fixture: first placeholder",
            CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        },
        new()
        {
            Id = Guid.Parse("9a1e5b4d-2c3f-4d7e-8b81-1d2c3e4f5a61"),
            Label = "Fixture: second placeholder",
            CreatedAt = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero),
        },
    ];
}
