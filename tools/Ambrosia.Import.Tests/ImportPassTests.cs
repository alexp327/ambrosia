using System.Net;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Models;
using Ambrosia.Import;

namespace Ambrosia.Import.Tests;

/// <summary>
/// What the developer is told at the end of a run, which is the only thing that
/// says whether the import is complete. The API is stubbed: its behaviour is
/// already covered by its own suite against a real Postgres, and what is under
/// test here is how this tool counts the answers.
/// </summary>
public sealed class ImportPassTests
{
    private static readonly DateOnly Reviewed = new(2026, 3, 4);

    private static SpreadsheetRow Matched(string title) =>
        new SpreadsheetRow { Artist = "Nas", Title = title, Rating = 9, DateReviewed = Reviewed }
            .With(new ProjectCandidate
            {
                MusicBrainzId = Guid.NewGuid(),
                Artist = "Nas",
                Title = title,
                Score = 100,
            });

    [Fact]
    public async Task Every_row_with_an_identifier_is_posted_and_counted()
    {
        var api = Api(HttpStatusCode.Created);

        var report = await new ImportPass(api.Client, new StubCatalog(), TextWriter.Null)
            .RunAsync([Matched("Illmatic"), Matched("It Was Written")], CancellationToken.None);

        Assert.Equal(2, report.Imported);
        Assert.Equal(0, report.Failed);
        Assert.Equal(2, api.Posts);
    }

    /// <summary>
    /// Re-running over rows already imported is a no-op: the API refuses a
    /// second Review of the same Project, and that is the answer a resumed run
    /// expects rather than a failure.
    /// </summary>
    [Fact]
    public async Task A_row_already_imported_is_reported_as_already_present()
    {
        var api = Api(HttpStatusCode.Conflict);

        var report = await new ImportPass(api.Client, new StubCatalog(), TextWriter.Null)
            .RunAsync([Matched("Illmatic")], CancellationToken.None);

        Assert.Equal(1, report.AlreadyPresent);
        Assert.Equal(0, report.Imported);
        Assert.Equal(0, report.Failed);
    }

    [Fact]
    public async Task A_row_with_no_identifier_is_skipped_rather_than_guessed_at()
    {
        var api = Api(HttpStatusCode.Created);

        var report = await new ImportPass(api.Client, new StubCatalog(), TextWriter.Null)
            .RunAsync(
                [new SpreadsheetRow { Artist = "Nas", Title = "Illmatic", DateReviewed = Reviewed }],
                CancellationToken.None);

        Assert.Equal(1, report.Skipped);
        Assert.Equal(0, api.Posts);
    }

    /// <summary>
    /// The rescue path: an identifier the developer typed in, with no metadata
    /// beside it, is looked up rather than made up.
    /// </summary>
    [Fact]
    public async Task A_rescued_row_is_looked_up_and_imported()
    {
        var api = Api(HttpStatusCode.Created);
        var rescued = Guid.NewGuid();

        var report = await new ImportPass(api.Client, new StubCatalog(rescued), TextWriter.Null)
            .RunAsync(
                [new SpreadsheetRow
                {
                    Artist = "Nas", Title = "Illmatic", MusicBrainzId = rescued, DateReviewed = Reviewed,
                }],
                CancellationToken.None);

        Assert.Equal(1, report.Imported);
    }

    [Fact]
    public async Task An_identifier_the_catalogue_does_not_know_is_skipped()
    {
        var api = Api(HttpStatusCode.Created);

        var report = await new ImportPass(api.Client, new StubCatalog(), TextWriter.Null)
            .RunAsync(
                [new SpreadsheetRow
                {
                    Artist = "Nas",
                    Title = "Illmatic",
                    MusicBrainzId = Guid.NewGuid(),
                    DateReviewed = Reviewed,
                }],
                CancellationToken.None);

        Assert.Equal(1, report.Skipped);
        Assert.Equal(0, api.Posts);
    }

    /// <summary>
    /// A date no format explains is not invented. The row is reported and left
    /// behind, like every other row the importer could not be sure about.
    /// </summary>
    [Fact]
    public async Task A_row_nobody_can_date_is_skipped_rather_than_dated_by_this_tool()
    {
        var api = Api(HttpStatusCode.Created);

        var report = await new ImportPass(api.Client, new StubCatalog(), TextWriter.Null)
            .RunAsync([Matched("Illmatic") with { DateReviewed = null }], CancellationToken.None);

        Assert.Equal(1, report.Skipped);
        Assert.Equal(0, api.Posts);
    }

    [Fact]
    public async Task A_row_the_api_refuses_is_reported_rather_than_swallowed()
    {
        var api = Api(HttpStatusCode.BadRequest);

        var report = await new ImportPass(api.Client, new StubCatalog(), TextWriter.Null)
            .RunAsync([Matched("Illmatic")], CancellationToken.None);

        Assert.Equal(1, report.Failed);
    }

    private static StubApi Api(HttpStatusCode status) => new(status);

    private sealed class StubApi(HttpStatusCode status)
    {
        private readonly Transport _transport = new(status);

        public HttpClient Client => new(_transport) { BaseAddress = new Uri("https://ambrosia.test/") };

        public int Posts => _transport.Posts;

        private sealed class Transport(HttpStatusCode status) : HttpMessageHandler
        {
            public int Posts { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                Posts++;
                return Task.FromResult(new HttpResponseMessage(status)
                {
                    Content = new StringContent("{}"),
                });
            }
        }
    }

    /// <summary>
    /// A catalogue that knows exactly the identifiers it was given, so a lookup
    /// either answers or does not, without a request leaving the process.
    /// </summary>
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
