using System.Net;
using System.Text.Json;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;

namespace Ambrosia.Api.Catalog;

/// <summary>
/// The Cover Art Archive, keyed by the identifier every Project already carries
/// (ADR-0001). Its own client, its own pacing, its own failures: an artwork
/// outage and a metadata outage are different events and must not look alike.
///
/// The thumbnail's URL is stored rather than the image, so the browser fetches
/// art lazily and a list never waits on it.
/// </summary>
public sealed class CoverArtArchiveSource(
    HttpClient client,
    ILogger<CoverArtArchiveSource> logger) : ICoverArtSource
{
    /// <summary>
    /// Small enough for a list row on a phone. The archive publishes the
    /// thumbnail sizes; 250 is the one this app's rows are laid out for.
    /// </summary>
    private const string ThumbnailSize = "250";

    public async Task<Result<string?>> FrontCoverUrlAsync(
        Guid musicBrainzId,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync(
                $"release-group/{musicBrainzId}", cancellationToken);

            // The ordinary state of an obscure release: the archive knows the
            // release-group and has nothing for it.
            if (response.StatusCode is HttpStatusCode.NotFound)
            {
                return Result<string?>.Success(null);
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "The cover art archive answered {StatusCode} for {MusicBrainzId}.",
                    (int)response.StatusCode,
                    musicBrainzId);

                return CoverArtErrors.Unavailable;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            return Result<string?>.Success(FrontThumbnail(document.RootElement));
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException
            && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "The cover art archive could not be reached.");

            return CoverArtErrors.Unavailable;
        }
    }

    /// <summary>
    /// The archive answers this address with a redirect to the release-group's
    /// front thumbnail, or a 404 where it has none, so the browser can follow it
    /// without this application making a request.
    /// </summary>
    public string? GuessFrontCoverUrl(Guid musicBrainzId) =>
        new Uri(client.BaseAddress!, $"release-group/{musicBrainzId}/front-{ThumbnailSize}").ToString();

    /// <summary>
    /// The front cover if the archive marks one, and nothing otherwise: a
    /// release-group's other images are backs and inserts, which a list row has
    /// no use for.
    /// </summary>
    private static string? FrontThumbnail(JsonElement root)
    {
        if (!root.TryGetProperty("images", out var images) || images.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var image in images.EnumerateArray())
        {
            if (!image.TryGetProperty("front", out var front) || front.ValueKind != JsonValueKind.True)
            {
                continue;
            }

            if (image.TryGetProperty("thumbnails", out var thumbnails)
                && thumbnails.TryGetProperty(ThumbnailSize, out var thumbnail)
                && thumbnail.ValueKind == JsonValueKind.String)
            {
                return thumbnail.GetString();
            }

            // No thumbnail generated yet: the full image is worse for a list but
            // better than a grey tile.
            return image.TryGetProperty("image", out var full) && full.ValueKind == JsonValueKind.String
                ? full.GetString()
                : null;
        }

        return null;
    }
}
