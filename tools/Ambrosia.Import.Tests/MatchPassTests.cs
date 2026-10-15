using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Models;
using Ambrosia.Import;

namespace Ambrosia.Import.Tests;

/// <summary>
/// What the developer is left holding after the first pass: two files, and a
/// reason beside every row that needs their attention. Nothing here contacts a
/// catalogue — the rule it applies is tested directly next door, and this is
/// about which file a row lands in and what it says when it gets there.
/// </summary>
public sealed class MatchPassTests
{
    private static readonly SpreadsheetRow Illmatic = new() { Artist = "Nas", Title = "Illmatic", Rating = 9 };

    private static ProjectCandidate Candidate(string artist, int score) => new()
    {
        MusicBrainzId = Guid.NewGuid(),
        Artist = artist,
        Title = "Illmatic",
        PrimaryType = "Album",
        FirstReleaseDate = "1994-04-15",
        Score = score,
    };

    [Fact]
    public async Task A_confident_match_carries_the_metadata_the_second_pass_needs()
    {
        var candidate = Candidate("Nas", 100);

        var report = await Pass(candidate).RunAsync([Illmatic], CancellationToken.None);

        var matched = Assert.Single(report.Matched);
        Assert.Empty(report.Unmatched);
        Assert.Equal(candidate.MusicBrainzId, matched.MusicBrainzId);
        // Carried through the file, so the import does not ask the catalogue
        // about the same release twice.
        Assert.Equal("1994-04-15", matched.Project!.FirstReleaseDate);
    }

    /// <summary>
    /// Story 20: a report of every row left behind. A near-miss is written out
    /// with what it nearly matched, so rescuing it is a paste rather than a
    /// search.
    /// </summary>
    [Fact]
    public async Task A_row_nothing_confidently_matched_is_reported_with_its_near_misses()
    {
        var nearly = Candidate("Nas Prime", 100);

        var report = await Pass(nearly).RunAsync([Illmatic], CancellationToken.None);

        Assert.Empty(report.Matched);
        var unmatched = Assert.Single(report.Unmatched);
        Assert.Null(unmatched.MusicBrainzId);
        Assert.Contains("Nas Prime", unmatched.Candidates);
        Assert.Contains(nearly.MusicBrainzId.ToString(), unmatched.Candidates);
    }

    [Fact]
    public async Task A_row_nothing_matched_at_all_says_so()
    {
        var report = await Pass().RunAsync([Illmatic], CancellationToken.None);

        Assert.Contains("Nothing matched", Assert.Single(report.Unmatched).Candidates);
    }

    /// <summary>
    /// An outage is not a failed match. The row is reported rather than dropped,
    /// so running the pass again over the unmatched file picks it up.
    /// </summary>
    [Fact]
    public async Task A_row_the_catalogue_could_not_answer_is_reported_rather_than_dropped()
    {
        var report = await new MatchPass(new FailingCatalog(), TextWriter.Null, Today)
            .RunAsync([Illmatic], CancellationToken.None);

        Assert.Empty(report.Matched);
        Assert.Contains("could not be reached", Assert.Single(report.Unmatched).Candidates);
    }

    /// <summary>
    /// Backlog mode goes through the same pass and the same rule, and a row
    /// keeps everything the sheet said about it on either side of the split.
    /// </summary>
    [Fact]
    public async Task A_backlog_row_is_matched_by_the_same_rule_and_keeps_what_the_sheet_said()
    {
        var candidate = Candidate("Nas", 100);
        BacklogRow[] rows =
        [
            new() { Artist = "Nas", Title = "Illmatic", Recommender = "A friend", Priority = true, DateRecommended = "3/1/2026" },
            new() { Artist = "Nas Prime", Title = "Illmatic", Recommender = "Nobody" },
        ];

        var report = await Pass(candidate).RunAsync(rows, CancellationToken.None);

        var matched = Assert.Single(report.Matched);
        Assert.Equal(candidate.MusicBrainzId, matched.MusicBrainzId);
        Assert.Equal("A friend", matched.Recommender);
        Assert.True(matched.Priority);
        Assert.Equal("3/1/2026", matched.DateRecommended);
        var unmatched = Assert.Single(report.Unmatched);
        Assert.Equal("Nobody", unmatched.Recommender);
        Assert.Contains(candidate.MusicBrainzId.ToString(), unmatched.Candidates);
    }

    /// <summary>
    /// A Date Recommended the import will refuse is said at match time, while
    /// the sheet is still open to fix it, not only when the import skips the
    /// row. It is a warning: the row still lands in its file, and the import
    /// still leaves it behind if nobody fixes it.
    /// </summary>
    [Theory]
    [InlineData("last spring")]
    [InlineData("10/16/2026")]
    public async Task A_backlog_row_with_an_unreadable_or_future_date_recommended_is_warned_about(string typed)
    {
        var log = new StringWriter();
        BacklogRow row = new() { Artist = "Nas", Title = "Illmatic", DateRecommended = typed };

        var report = await new MatchPass(new StubCatalog([Candidate("Nas", 100)]), log, Today)
            .RunAsync([row], CancellationToken.None);

        Assert.Equal(typed, Assert.Single(report.Matched).DateRecommended);
        Assert.Contains($"date recommended '{typed}'", log.ToString());
    }

    [Fact]
    public async Task A_backlog_row_dated_today_is_not_warned_about()
    {
        var log = new StringWriter();
        BacklogRow row = new() { Artist = "Nas", Title = "Illmatic", DateRecommended = "10/15/2026" };

        await new MatchPass(new StubCatalog([Candidate("Nas", 100)]), log, Today)
            .RunAsync([row], CancellationToken.None);

        Assert.Empty(log.ToString());
    }

    private static readonly FixedTime Today = new(new DateTimeOffset(2026, 10, 15, 12, 0, 0, TimeSpan.Zero));

    private static MatchPass Pass(params ProjectCandidate[] candidates) =>
        new(new StubCatalog(candidates), TextWriter.Null, Today);

    private sealed class StubCatalog(ProjectCandidate[] candidates) : IProjectCatalog
    {
        public Task<Result<IReadOnlyList<ProjectCandidate>>> SearchAsync(
            string query,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result<IReadOnlyList<ProjectCandidate>>.Success(candidates));

        public Task<Result<ProjectCandidate?>> LookupAsync(
            Guid musicBrainzId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException("The first pass does not look identifiers up.");
    }

    private sealed class FailingCatalog : IProjectCatalog
    {
        public Task<Result<IReadOnlyList<ProjectCandidate>>> SearchAsync(
            string query,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result<IReadOnlyList<ProjectCandidate>>.Failure(CatalogErrors.Unavailable));

        public Task<Result<ProjectCandidate?>> LookupAsync(
            Guid musicBrainzId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException("The first pass does not look identifiers up.");
    }
}
