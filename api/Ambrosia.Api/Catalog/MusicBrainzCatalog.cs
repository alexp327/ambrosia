using System.Net;
using System.Text.Json;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Models;
using Microsoft.Extensions.Caching.Memory;

namespace Ambrosia.Api.Catalog;

/// <summary>
/// The MusicBrainz web service, and the only file in the application that knows
/// what MusicBrainz's JSON looks like. Everything it returns is this project's
/// own <see cref="ProjectCandidate"/>; nothing above it can tell where a
/// candidate came from, which is the test of whether the seam is real.
/// ADR-0002, ADR-0009.
///
/// How a search is phrased is <see cref="SearchQuery"/>, and which result comes
/// first is <see cref="SearchRanking"/>.
///
/// Retries, backoff and pacing are not here: they are handlers on the client
/// this is given, so no implementation can forget them.
/// </summary>
public sealed class MusicBrainzCatalog(
    HttpClient client,
    IMemoryCache cache,
    CatalogOptions options,
    ILogger<MusicBrainzCatalog> logger) : IProjectCatalog
{
    public async Task<Result<IReadOnlyList<ProjectCandidate>>> SearchAsync(
        string query,
        CancellationToken cancellationToken)
    {
        var trimmed = query.Trim();

        // Repeating a search — which is what going back to correct a choice
        // does — must not spend a request against a rate-limited service.
        if (cache.TryGetValue<IReadOnlyList<ProjectCandidate>>(SearchKey(trimmed), out var cached))
        {
            return Result<IReadOnlyList<ProjectCandidate>>.Success(cached!);
        }

        var path = $"release-group?query={Uri.EscapeDataString(SearchQuery.For(trimmed))}"
            + $"&limit={options.SearchPoolSize}&fmt=json";

        var fetched = await FetchAsync(path, cancellationToken);

        if (!fetched.IsSuccess)
        {
            return fetched.Error;
        }

        using var document = fetched.Value;

        if (document is null)
        {
            // A search cannot be "not found"; if it somehow is, an empty result
            // says the same thing to a reviewer without inventing a failure.
            return Result<IReadOnlyList<ProjectCandidate>>.Success([]);
        }

        // Cut only after re-ordering: the album somebody meant can be well down
        // MusicBrainz's own order.
        ProjectCandidate[] candidates = document.RootElement.TryGetProperty("release-groups", out var groups)
            ? [.. SearchRanking
                .Rank(trimmed, groups.EnumerateArray().Select(group => (CandidateFrom(group), ReleaseCount(group))))
                .Take(options.SearchLimit)]
            : [];

        cache.Set(SearchKey(trimmed), (IReadOnlyList<ProjectCandidate>)candidates, options.CacheDuration);

        return candidates;
    }

    public async Task<Result<ProjectCandidate?>> LookupAsync(
        Guid musicBrainzId,
        CancellationToken cancellationToken)
    {
        // Genres are asked for by name here, where one lookup can afford the
        // extra work; a search of twenty-five results could not.
        var fetched = await FetchAsync(
            $"release-group/{musicBrainzId}?inc=artist-credits+genres&fmt=json", cancellationToken);

        if (!fetched.IsSuccess)
        {
            return fetched.Error;
        }

        using var document = fetched.Value;

        // Success with nothing: the identifier was typed wrong, which is not a
        // failure of the catalogue.
        return document is null ? null : CandidateFrom(document.RootElement);
    }

    private static string SearchKey(string query) => $"catalog:search:{query.ToLowerInvariant()}";

    /// <summary>
    /// One request, already retried and paced by the client's handlers. Success
    /// with a null document means the service answered "no such thing"; a
    /// failure means it did not answer at all.
    /// </summary>
    private async Task<Result<JsonDocument?>> FetchAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync(path, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return Result<JsonDocument?>.Success(null);
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "The catalogue answered {StatusCode} for {Path}.", (int)response.StatusCode, path);

                return CatalogErrors.Unavailable;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);

            return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException
            && !cancellationToken.IsCancellationRequested)
        {
            // An outage is expected often enough to be part of the contract, so
            // it becomes the documented failure rather than a 500. ADR-0002.
            logger.LogWarning(exception, "The catalogue could not be reached for {Path}.", path);

            return CatalogErrors.Unavailable;
        }
    }

    private static ProjectCandidate CandidateFrom(JsonElement group) => new()
    {
        MusicBrainzId = group.GetProperty("id").GetGuid(),
        Artist = ArtistCredit(group),
        Title = Text(group, "title") ?? string.Empty,
        PrimaryType = Text(group, "primary-type"),
        SecondaryTypes = Strings(group, "secondary-types"),
        FirstReleaseDate = Text(group, "first-release-date"),
        Genres = Genres(group),
        // Only a search scores its results; a lookup by identifier is not a
        // guess, and zero here is never read.
        Score = group.TryGetProperty("score", out var score) && score.TryGetInt32(out var value) ? value : 0,
    };

    /// <summary>
    /// MusicBrainz sends a credit in parts, so that "Jay-Z &amp; Kanye West"
    /// keeps its join phrase. A reviewer reads the whole line, so the parts are
    /// joined once here rather than by everything that renders an artist.
    /// </summary>
    private static string ArtistCredit(JsonElement group)
    {
        if (!group.TryGetProperty("artist-credit", out var credits) || credits.ValueKind != JsonValueKind.Array)
        {
            return string.Empty;
        }

        return string.Concat(credits.EnumerateArray()
            .Select(credit => (Text(credit, "name") ?? string.Empty) + (Text(credit, "joinphrase") ?? string.Empty)))
            .Trim();
    }

    private static string? Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static IReadOnlyList<string> Strings(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray().Select(item => item.GetString()).OfType<string>()]
            : [];

    /// <summary>
    /// A lookup returns curated genres; a search returns raw tags, and only a
    /// search can afford to — asking for genres on twenty-five results would
    /// cost twenty-five lookups.
    ///
    /// Tags are whatever anyone typed. Illmatic's include "winter", "drugs" and
    /// "male vocalist" alongside "east coast hip hop", so only the ones several
    /// people voted for are taken, and only a few of those: a genre nobody
    /// agrees on is not a genre.
    /// </summary>
    private static IReadOnlyList<string> Genres(JsonElement group)
    {
        var genres = Names(group, "genres", minimumVotes: 0);

        return genres.Count > 0 ? genres : Names(group, "tags", MinimumTagVotes).Take(MaximumTags).ToArray();
    }

    private const int MinimumTagVotes = 3;

    private const int MaximumTags = 5;

    private static IReadOnlyList<string> Names(JsonElement element, string property, int minimumVotes) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray()
                .Where(item => Votes(item) >= minimumVotes)
                .OrderByDescending(Votes)
                .Select(item => Text(item, "name"))
                .OfType<string>()]
            : [];

    private static int Votes(JsonElement tag) => Count(tag);

    /// <summary>How many times a release-group was released. Only a search says.</summary>
    private static int ReleaseCount(JsonElement group) => Count(group);

    private static int Count(JsonElement element) =>
        element.TryGetProperty("count", out var count) && count.TryGetInt32(out var value) ? value : 0;
}
