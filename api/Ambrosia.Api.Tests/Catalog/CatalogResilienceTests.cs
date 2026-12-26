using System.Net;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Catalog;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Tests.Harness;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ambrosia.Api.Tests.Catalog;

/// <summary>
/// The catalogue against a stubbed transport, never the live service: ADR-0002
/// measured roughly one search in four failing, and a suite that inherits that
/// is a suite nobody can trust. ADR-0009.
///
/// What is asserted is what a caller sees — a result, a documented failure, a
/// second search that costs no request — not which URL was built or how the
/// answer was parsed.
/// </summary>
public sealed class CatalogResilienceTests
{
    private const string OneResult =
        """
        {
          "release-groups": [
            {
              "id": "28298e2c-4d70-3eed-a0f5-a3280c662b3d",
              "score": 100,
              "title": "Illmatic",
              "primary-type": "Album",
              "first-release-date": "1994-04-19",
              "artist-credit": [{ "name": "Nas" }]
            }
          ]
        }
        """;

    [Fact]
    public async Task A_search_that_fails_once_still_answers()
    {
        var (catalog, transport, _) = Catalogue(
            StubTransport.Answering(HttpStatusCode.ServiceUnavailable),
            StubTransport.Answering(HttpStatusCode.OK, OneResult));

        var result = await catalog.SearchAsync("Illmatic", CancellationToken.None);

        Assert.True(result.IsSuccess);
        var candidate = Assert.Single(result.Value);
        Assert.Equal("Illmatic", candidate.Title);
        Assert.Equal("Nas", candidate.Artist);
        Assert.Equal(2, transport.Requests.Count);
    }

    [Fact]
    public async Task A_search_that_keeps_failing_reports_a_failure_rather_than_retrying_forever()
    {
        var (catalog, transport, options) = Catalogue(
            StubTransport.Answering(HttpStatusCode.ServiceUnavailable));

        var result = await catalog.SearchAsync("Illmatic", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(CatalogErrors.Unavailable, result.Error);
        Assert.Equal(options.MusicBrainzAttempts, transport.Requests.Count);
    }

    [Fact]
    public async Task A_refused_connection_is_retried_like_any_other_transient_failure()
    {
        var (catalog, transport, _) = Catalogue(
            () => throw new HttpRequestException("Connection refused."),
            StubTransport.Answering(HttpStatusCode.OK, OneResult));

        var result = await catalog.SearchAsync("Illmatic", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, transport.Requests.Count);
    }

    /// <summary>
    /// Going back to correct a choice repeats the search a reviewer just ran, and
    /// that must be instant rather than another request against a service with a
    /// published rate limit.
    /// </summary>
    [Fact]
    public async Task Repeating_a_search_costs_no_further_request()
    {
        var (catalog, transport, _) = Catalogue(StubTransport.Answering(HttpStatusCode.OK, OneResult));

        await catalog.SearchAsync("Illmatic", CancellationToken.None);
        var again = await catalog.SearchAsync("Illmatic", CancellationToken.None);

        Assert.True(again.IsSuccess);
        Assert.Single(again.Value);
        Assert.Single(transport.Requests);
    }

    [Fact]
    public async Task An_identifier_the_catalogue_does_not_know_is_an_answer_and_not_a_failure()
    {
        var (catalog, transport, _) = Catalogue(StubTransport.Answering(HttpStatusCode.NotFound));

        var result = await catalog.LookupAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value);
        // Not retried: a 404 is a definite answer, and repeating it would spend
        // a request the rate limiter has to pay for.
        Assert.Single(transport.Requests);
    }

    [Fact]
    public async Task Every_request_identifies_the_application_with_contact_information()
    {
        var (catalog, transport, options) = Catalogue(StubTransport.Answering(HttpStatusCode.OK, OneResult));

        await catalog.SearchAsync("Illmatic", CancellationToken.None);

        var sent = Assert.Single(transport.Requests).Headers.UserAgent.ToString();
        Assert.Equal(options.UserAgent, sent);
        // A free service blocks callers it cannot contact, so the address is the
        // point rather than the name.
        Assert.Contains("http", sent, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Attempts are spaced whether or not the first one worked: MusicBrainz
    /// publishes one request per second and blocks the addresses that ignore it.
    /// The waiting itself is faked, so this asserts the gap without spending it.
    /// </summary>
    [Fact]
    public async Task Successive_requests_are_spaced_by_the_published_limit()
    {
        var waits = new List<TimeSpan>();
        var (catalog, _, options) = Catalogue(
            waits, StubTransport.Answering(HttpStatusCode.OK, OneResult));

        await catalog.SearchAsync("Illmatic", CancellationToken.None);
        await catalog.SearchAsync("Acid Rap", CancellationToken.None);

        // One wait, before the second request: the first had nothing to wait for.
        var spacing = Assert.Single(waits);
        Assert.InRange(spacing, TimeSpan.Zero, options.MinimumRequestInterval);
    }

    /// <summary>
    /// MusicBrainz's failures come in short runs and clear in a second or two,
    /// so a wait that doubles would spend the time limit on fewer attempts.
    /// </summary>
    [Fact]
    public async Task Retries_come_at_a_steady_gap_no_shorter_than_the_published_limit()
    {
        var waits = new List<TimeSpan>();
        var (catalog, _, options) = Catalogue(
            waits, StubTransport.Answering(HttpStatusCode.ServiceUnavailable));

        await catalog.SearchAsync("Illmatic", CancellationToken.None);

        var gaps = waits.Where(wait => wait > TimeSpan.Zero).ToArray();
        Assert.Equal(options.MusicBrainzAttempts - 1, gaps.Length);
        // A little under the interval: the wait is what's left of it.
        Assert.All(gaps, gap => Assert.InRange(
            gap, options.MinimumRequestInterval * 0.8, options.MinimumRequestInterval));
    }

    /// <summary>
    /// One limit covers every attempt and the waits between them, so a service
    /// that accepts a search and never answers can't keep a reviewer waiting.
    /// </summary>
    [Fact]
    public async Task A_search_nobody_answers_is_given_up_at_the_time_limit()
    {
        var options = new CatalogOptions { SearchTimeLimit = TimeSpan.FromMilliseconds(200) };
        await using var services = Registered(options, new SilentTransport());

        var search = services.GetRequiredService<IProjectCatalog>().SearchAsync("Illmatic", CancellationToken.None);
        var result = await search.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(result.IsSuccess);
        Assert.Equal(CatalogErrors.Unavailable, result.Error);
    }

    /// <summary>
    /// The archive isn't what fails half the time, and saving a Review waits on
    /// it, so search's extra attempts are search's alone.
    /// </summary>
    [Fact]
    public async Task Search_is_tried_five_times_and_artwork_three()
    {
        var options = new CatalogOptions
        {
            MinimumRequestInterval = TimeSpan.Zero,
            CoverArtInitialBackoff = TimeSpan.Zero,
        };
        var transport = new StubTransport(StubTransport.Answering(HttpStatusCode.ServiceUnavailable));
        await using var services = Registered(options, transport);

        await services.GetRequiredService<IProjectCatalog>().SearchAsync("Illmatic", CancellationToken.None);
        Assert.Equal(5, transport.Requests.Count);

        transport.Requests.Clear();
        await services.GetRequiredService<ICoverArtSource>().FrontCoverUrlAsync(Guid.NewGuid(), CancellationToken.None);
        Assert.Equal(3, transport.Requests.Count);
    }

    /// <summary>
    /// Both services as the application registers them, handlers and time limits
    /// included, with only the far end replaced.
    /// </summary>
    private static ServiceProvider Registered(CatalogOptions options, HttpMessageHandler transport)
    {
        var services = new ServiceCollection().AddLogging().AddCatalog(options);
        services.AddHttpClient<IProjectCatalog, MusicBrainzCatalog>().ConfigurePrimaryHttpMessageHandler(() => transport);
        services.AddHttpClient<ICoverArtSource, CoverArtArchiveSource>().ConfigurePrimaryHttpMessageHandler(() => transport);

        return services.BuildServiceProvider();
    }

    /// <summary>Accepts a request and never answers it.</summary>
    private sealed class SilentTransport : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("Unreachable: the wait above only ends by being cancelled.");
        }
    }

    private static (MusicBrainzCatalog Catalog, StubTransport Transport, CatalogOptions Options) Catalogue(
        params Func<HttpResponseMessage>[] script) =>
        Catalogue([], script);

    /// <summary>
    /// The real implementation, with the real handlers, over a scripted
    /// transport. Waiting is recorded instead of spent, so a test of backoff
    /// takes no longer than one without it.
    /// </summary>
    private static (MusicBrainzCatalog Catalog, StubTransport Transport, CatalogOptions Options) Catalogue(
        List<TimeSpan> waits,
        params Func<HttpResponseMessage>[] script)
    {
        var options = new CatalogOptions();
        var transport = new StubTransport(script);

        Task Record(TimeSpan duration, CancellationToken cancellationToken)
        {
            waits.Add(duration);
            return Task.CompletedTask;
        }

        var pacing = new PacingHandler(options.MinimumRequestInterval, Record) { InnerHandler = transport };
        var retrying = new RetryingHandler(options.MusicBrainzAttempts, TimeSpan.Zero, Record)
        {
            InnerHandler = pacing,
        };

        var client = new HttpClient(retrying) { BaseAddress = new Uri("https://catalogue.test/") };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);

        return (
            new MusicBrainzCatalog(
                client,
                new MemoryCache(new MemoryCacheOptions()),
                options,
                NullLogger<MusicBrainzCatalog>.Instance),
            transport,
            options);
    }
}
