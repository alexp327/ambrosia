namespace Ambrosia.Api.Models;

/// <summary>
/// A release-group the catalogue offers, in this application's own shape. It is
/// deliberately not MusicBrainz's response: the whole point of the catalogue
/// seam (ADR-0002, ADR-0009) is that review code never learns where a candidate
/// came from, so a local dump can supply one later without touching anything
/// here.
///
/// A candidate is not a <see cref="Project"/>. It becomes one only when a
/// reviewer picks it and reviews or backlogs it, which is the moment its fields
/// are copied onto a row this application owns.
/// </summary>
public sealed record ProjectCandidate
{
    public required Guid MusicBrainzId { get; init; }

    /// <summary>The artist credit as the catalogue renders it, already joined.</summary>
    public required string Artist { get; init; }

    public required string Title { get; init; }

    public string? PrimaryType { get; init; }

    public IReadOnlyList<string> SecondaryTypes { get; init; } = [];

    /// <summary>
    /// Text rather than a date, for the reason <see cref="Project.FirstReleaseDate"/>
    /// gives: catalogue release dates are partial and the precision is worth keeping.
    /// </summary>
    public string? FirstReleaseDate { get; init; }

    public IReadOnlyList<string> Genres { get; init; } = [];

    /// <summary>
    /// How well the catalogue thinks this answers the search, 0–100, as the
    /// catalogue reports it. Not part of the search response and read by nothing
    /// today: a person picking from a list judges the match themselves.
    /// </summary>
    public int Score { get; init; }

    /// <summary>The same derivation a Project renders, so a chooser row reads alike.</summary>
    public string? DisplayType => Models.DisplayType.For(PrimaryType, SecondaryTypes);
}
