using System.Net;
using System.Text.Json;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Models;
using Ambrosia.Import;

namespace Ambrosia.Import.Tests;

/// <summary>
/// The backlog import pass, as <see cref="ImportPassTests"/> tests the reviews
/// one: what is posted, and how the answers are counted. The API is stubbed;
/// its own suite covers what it does with the body.
/// </summary>
public sealed class BacklogImportPassTests
{
    private static readonly FixedTime Today = new(new DateTimeOffset(2026, 10, 15, 12, 0, 0, TimeSpan.Zero));

    private static BacklogRow Matched(string title, string dateRecommended = "") =>
        new BacklogRow { Artist = "Nas", Title = title, DateRecommended = dateRecommended }
            .With(new ProjectCandidate { MusicBrainzId = Guid.NewGuid(), Artist = "Nas", Title = title, Score = 100 });

    [Fact]
    public async Task A_row_is_posted_to_the_backlog_with_recommender_priority_and_date_recommended()
    {
        var api = new StubApi(HttpStatusCode.Created);
        var row = Matched("Illmatic", "3/1/2026") with { Recommender = "new release", Priority = true };

        var report = await Pass(api).RunAsync([row], CancellationToken.None);

        Assert.Equal(1, report.Imported);
        var (path, body) = Assert.Single(api.Posts);
        Assert.Equal("/api/backlog", path);
        var json = JsonDocument.Parse(body).RootElement;
        Assert.Equal(row.MusicBrainzId!.Value, json.GetProperty("project").GetProperty("musicBrainzId").GetGuid());
        Assert.Equal("new release", json.GetProperty("recommender").GetString());
        Assert.True(json.GetProperty("priority").GetBoolean());
        Assert.Equal("2026-03-01", json.GetProperty("dateRecommended").GetString());
    }

    [Fact]
    public async Task A_blank_date_recommended_is_posted_as_none()
    {
        var api = new StubApi(HttpStatusCode.Created);

        var report = await Pass(api).RunAsync([Matched("Illmatic")], CancellationToken.None);

        Assert.Equal(1, report.Imported);
        var json = JsonDocument.Parse(Assert.Single(api.Posts).Body).RootElement;
        Assert.Equal(JsonValueKind.Null, json.GetProperty("dateRecommended").ValueKind);
        Assert.False(json.GetProperty("priority").GetBoolean());
        // A blank recommender is none, not an empty name.
        Assert.Equal(JsonValueKind.Null, json.GetProperty("recommender").ValueKind);
    }

    [Theory]
    [InlineData("last spring")]
    [InlineData("25/12/2025")]
    [InlineData("10/16/2026")]
    public async Task A_row_with_an_unreadable_or_future_date_recommended_is_reported_and_skipped(string typed)
    {
        var api = new StubApi(HttpStatusCode.Created);
        var log = new StringWriter();

        var report = await new ImportPass(api.Client, new StubCatalog(), log, Today)
            .RunAsync([Matched("Illmatic", typed)], CancellationToken.None);

        Assert.Equal(1, report.Skipped);
        Assert.Empty(api.Posts);
        Assert.Contains(typed, log.ToString());
    }

    [Fact]
    public async Task Today_is_not_the_future()
    {
        var api = new StubApi(HttpStatusCode.Created);

        var report = await Pass(api).RunAsync([Matched("Illmatic", "10/15/2026")], CancellationToken.None);

        Assert.Equal(1, report.Imported);
    }

    /// <summary>
    /// A Project already in the Backlog is a conflict, which a re-run expects:
    /// the import is resumable without any deduplication of its own.
    /// </summary>
    [Fact]
    public async Task Every_answer_is_counted()
    {
        var api = new StubApi(HttpStatusCode.Created, HttpStatusCode.Conflict, HttpStatusCode.BadRequest);

        var report = await Pass(api).RunAsync(
            [
                Matched("Illmatic"),
                Matched("It Was Written"),
                Matched("I Am..."),
                new BacklogRow { Artist = "Nas", Title = "Stillmatic" },
            ],
            CancellationToken.None);

        Assert.Equal(1, report.Imported);
        Assert.Equal(1, report.AlreadyPresent);
        Assert.Equal(1, report.Failed);
        Assert.Equal(1, report.Skipped);
        Assert.Equal(3, api.Posts.Count);
    }

    [Fact]
    public async Task A_rescued_row_is_looked_up_and_imported()
    {
        var api = new StubApi(HttpStatusCode.Created);
        var rescued = Guid.NewGuid();

        var report = await new ImportPass(api.Client, new StubCatalog(rescued), TextWriter.Null, Today)
            .RunAsync([new BacklogRow { Artist = "Nas", Title = "Illmatic", MusicBrainzId = rescued }], CancellationToken.None);

        Assert.Equal(1, report.Imported);
        var json = JsonDocument.Parse(Assert.Single(api.Posts).Body).RootElement;
        Assert.Equal(rescued, json.GetProperty("project").GetProperty("musicBrainzId").GetGuid());
    }

    [Fact]
    public async Task An_identifier_the_catalogue_does_not_know_is_skipped()
    {
        var api = new StubApi(HttpStatusCode.Created);

        var report = await Pass(api).RunAsync(
            [new BacklogRow { Artist = "Nas", Title = "Illmatic", MusicBrainzId = Guid.NewGuid() }],
            CancellationToken.None);

        Assert.Equal(1, report.Skipped);
        Assert.Empty(api.Posts);
    }

    private static ImportPass Pass(StubApi api) => new(api.Client, new StubCatalog(), TextWriter.Null, Today);

    /// <summary>Answers each post with the next status, then the last one again.</summary>
    private sealed class StubApi(params HttpStatusCode[] statuses)
    {
        private readonly Transport _transport = new(statuses);

        public HttpClient Client => new(_transport) { BaseAddress = new Uri("https://ambrosia.test/") };

        public IReadOnlyList<(string Path, string Body)> Posts => _transport.Posts;

        private sealed class Transport(HttpStatusCode[] statuses) : HttpMessageHandler
        {
            public List<(string Path, string Body)> Posts { get; } = [];

            protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                Posts.Add((
                    request.RequestUri!.AbsolutePath,
                    request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken)));
                return new HttpResponseMessage(statuses[Math.Min(Posts.Count, statuses.Length) - 1])
                {
                    Content = new StringContent("{}"),
                };
            }
        }
    }

    /// <summary>The fifteenth of October 2026, whenever the tests run.</summary>
    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class StubCatalog(params Guid[] known) : IProjectCatalog
    {
        public Task<Result<IReadOnlyList<ProjectCandidate>>> SearchAsync(
            string query,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException("The second pass does not search.");

        public Task<Result<ProjectCandidate?>> LookupAsync(
            Guid musicBrainzId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result<ProjectCandidate?>.Success(
                known.Contains(musicBrainzId)
                    ? new ProjectCandidate { MusicBrainzId = musicBrainzId, Artist = "Nas", Title = "Illmatic" }
                    : null));
    }
}
