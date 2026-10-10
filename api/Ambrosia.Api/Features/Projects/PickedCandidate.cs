using Ambrosia.Api.Models;
using FluentValidation;

namespace Ambrosia.Api.Features.Projects;

/// <summary>
/// The picked candidate, exactly as the chooser had it, sent with the Review or
/// Backlog Entry that makes it a Project. Sent by the client rather than looked
/// up again, because ADR-0002 says the catalogue is read at search time only:
/// saving must not be able to fail because somebody else's service is down.
///
/// There is no way to reach this with metadata a person typed — a search is the
/// only thing that produces a candidate, and a MusicBrainz identifier is
/// mandatory (ADR-0001).
/// </summary>
public sealed record PickedCandidate(
    Guid MusicBrainzId,
    string Artist,
    string Title,
    string? PrimaryType,
    IReadOnlyList<string>? SecondaryTypes,
    string? FirstReleaseDate,
    IReadOnlyList<string>? Genres)
{
    public ProjectCandidate ToCandidate() => new()
    {
        MusicBrainzId = MusicBrainzId,
        Artist = Artist,
        Title = Title,
        PrimaryType = PrimaryType,
        SecondaryTypes = SecondaryTypes ?? [],
        FirstReleaseDate = FirstReleaseDate,
        Genres = Genres ?? [],
    };
}

/// <summary>
/// Shape only, and the same for every use case that takes a picked candidate,
/// so the rules for what one may look like are written once. ADR-0008.
/// </summary>
public sealed class PickedCandidateValidator : AbstractValidator<PickedCandidate>
{
    public PickedCandidateValidator()
    {
        // A Project's identity, and the one thing about it that cannot be
        // missing: ADR-0001.
        RuleFor(project => project.MusicBrainzId).NotEmpty();
        RuleFor(project => project.Artist).NotEmpty().MaximumLength(500);
        RuleFor(project => project.Title).NotEmpty().MaximumLength(500);
        RuleFor(project => project.PrimaryType).MaximumLength(50);
        // The stored column holds a partial date as text — "1994", "1994-09",
        // "1994-09-13" — and nothing longer is a date.
        RuleFor(project => project.FirstReleaseDate).MaximumLength(10);
    }
}
