using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambrosia.Api.Models;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests;

/// <summary>
/// Narrowing, ordering, searching and paging the Backlog, through the same query
/// string the browser's URL writes (ADR-0011). The Backlog is put in place the
/// way a reviewer puts it there, a day apart, with two of its Projects
/// reviewed. ADR-0005.
///
/// <list type="table">
/// <item>Dummy: Portishead, Album, 1994-08-22, trip hop. Added 1 January, by Mom on 25 December 2025. Not reviewed.</item>
/// <item>My Iron Lung: Radiohead, EP, no date, no genres. Added 1 February, by nobody on no day. Reviewed. Priority.</item>
/// <item>Illmatic: Nas, Album, 1994-04-15, hip hop. Added 1 March, by bob on 20 February 2026. Reviewed.</item>
/// <item>Acid Rap: Chance the Rapper, Mixtape, 2013-04-30, hip hop. Added 1 April, by A friend on 1 November 2025. Not reviewed. Priority.</item>
/// </list>
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class BacklogListTests(PostgresFixture postgres) : IDisposable
{
    private static readonly ProjectCandidate Illmatic = FakeCatalog.FixtureCandidates[0];
    private static readonly ProjectCandidate AcidRap = FakeCatalog.FixtureCandidates[1];
    private static readonly ProjectCandidate MyIronLung = FakeCatalog.FixtureCandidates[2];
    private static readonly ProjectCandidate Dummy = FakeCatalog.Unreviewed;

    private readonly List<AmbrosiaApiFactory> _factories = [];

    private string? _connectionString;

    /// <summary>Priority first, and within each, the longest-waiting first.</summary>
    [Fact]
    public async Task With_no_parameters_every_entry_comes_priority_first_then_oldest_added()
    {
        using var client = await BacklogAsync();

        Assert.Equal(["My Iron Lung", "Acid Rap", "Dummy", "Illmatic"], await TitlesAsync(client, ""));
    }

    /// <summary>
    /// Entries alike in priority and added in the same instant still come in
    /// the same order every time: by their own id.
    /// </summary>
    [Fact]
    public async Task Entries_added_together_are_ordered_by_id()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        using var client = Client(
            connectionString,
            AmbrosiaApiFactory.DefaultUserId,
            new FixedClock(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)));
        foreach (var candidate in new[] { Dummy, Illmatic, AcidRap, MyIronLung })
        {
            (await client.PostAsJsonAsync("/api/backlog", NewBacklogEntry.Of(candidate, priority: true)))
                .EnsureSuccessStatusCode();
        }

        foreach (var query in new[] { "", "sort=priority", "sort=-priority" })
        {
            var ids = await IdsAsync(client, query);

            // A uuid orders as its text does, which a Guid does not.
            Assert.Equal(ids.Order(StringComparer.Ordinal), ids);
        }
    }

    // Thirty entries added in one instant, so only the final tiebreak orders
    // them: a page boundary that fell inside a tie could repeat or skip a row.
    [Fact]
    public async Task Page_through_the_backlog_showing_every_entry_exactly_once()
    {
        using var client = await ManyAsync(30);

        var first = await PageOf(client, "page=1&size=25");
        var second = await PageOf(client, "page=2&size=25");
        var whole = await PageOf(client, "page=1&size=100");

        Assert.Equal(25, first.Items.Length);
        Assert.Equal(5, second.Items.Length);
        Assert.Equal(30, first.Total);
        Assert.Equal(30, second.Total);
        Assert.Equal(TitlesOf(whole.Items), TitlesOf(first.Items).Concat(TitlesOf(second.Items)));
        Assert.Equal(30, TitlesOf(whole.Items).Distinct().Count());
    }

    [Fact]
    public async Task Count_every_match_of_the_filters_whatever_page_is_asked_for()
    {
        using var client = await ManyAsync(30);

        // Every third is Mom's, so bob's are 20 of the 30.
        var page = await PageOf(client, "page=1&size=25&recommender=bob");

        Assert.Equal(20, page.Total);
        Assert.Equal(20, page.Items.Length);
    }

    [Fact]
    public async Task Return_no_entries_but_the_real_total_for_a_page_past_the_end()
    {
        using var client = await BacklogAsync();

        var page = await PageOf(client, "page=2&size=25");

        Assert.Empty(page.Items);
        Assert.Equal(4, page.Total);
    }

    /// <summary>Added last, the priority entries still lead the first page.</summary>
    [Fact]
    public async Task Priority_entries_lead_the_first_page_in_the_default_order()
    {
        using var client = await ManyAsync(30, priorities: 2);

        var page = await PageOf(client, "page=1&size=25");

        Assert.Equal(32, page.Total);
        Assert.Equal(25, page.Items.Length);
        Assert.Equal(["Priority 0", "Priority 1"], TitlesOf(page.Items)[..2].Order());
        Assert.All(TitlesOf(page.Items)[2..], title => Assert.StartsWith("Tape", title));
    }

    [Theory]
    [InlineData("size=100", "page")]
    [InlineData("page=1", "size")]
    [InlineData("", "page")]
    [InlineData("", "size")]
    [InlineData("page=&size=100", "page")]
    [InlineData("page=one&size=100", "page")]
    [InlineData("page=0&size=100", "page")]
    [InlineData("page=-1&size=100", "page")]
    [InlineData("page=1.5&size=100", "page")]
    [InlineData("page=99999999&size=100", "page")]
    [InlineData("page=1&page=2&size=100", "page")]
    [InlineData("page=1&size=50", "size")]
    [InlineData("page=1&size=0", "size")]
    [InlineData("page=1&size=all", "size")]
    [InlineData("page=1&size=25&size=100", "size")]
    public async Task Refuse_a_missing_or_invalid_page_or_size(string query, string parameter)
    {
        using var client = await BacklogAsync();

        var response = await client.GetAsync($"/api/backlog?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(parameter, out _));
    }

    [Theory]
    [InlineData("artist=Nas", new[] { "Illmatic" })]
    [InlineData("artist=!Nas,Radiohead", new[] { "Acid Rap", "Dummy" })]
    [InlineData("title=LUNG", new[] { "My Iron Lung" })]
    [InlineData("title=!i", new[] { "Dummy" })]
    [InlineData("type=Album", new[] { "Dummy", "Illmatic" })]
    [InlineData("type=Mixtape,EP", new[] { "My Iron Lung", "Acid Rap" })]
    [InlineData("type=!Album", new[] { "My Iron Lung", "Acid Rap" })]
    [InlineData("released=1990..1999", new[] { "Dummy", "Illmatic" })]
    [InlineData("released=2000..", new[] { "Acid Rap" })]
    [InlineData("genre=hip hop", new[] { "Acid Rap", "Illmatic" })]
    [InlineData("genre=trip hop,east coast hip hop", new[] { "Dummy", "Illmatic" })]
    [InlineData("genre=!hip hop", new[] { "My Iron Lung", "Dummy" })]
    [InlineData("recommender=Mom", new[] { "Dummy" })]
    [InlineData("recommender=", new[] { "My Iron Lung" })]
    [InlineData("recommender=!Mom,", new[] { "Acid Rap", "Illmatic" })]
    [InlineData("reviewed=yes", new[] { "My Iron Lung", "Illmatic" })]
    [InlineData("reviewed=no", new[] { "Acid Rap", "Dummy" })]
    [InlineData("type=Album&reviewed=no", new[] { "Dummy" })]
    [InlineData("priority=yes", new[] { "My Iron Lung", "Acid Rap" })]
    [InlineData("priority=no", new[] { "Dummy", "Illmatic" })]
    [InlineData("recommended=2025-12-25..", new[] { "Dummy", "Illmatic" })]
    [InlineData("recommended=..2025-12-25", new[] { "Acid Rap", "Dummy" })]
    [InlineData("recommended=2025-11-01..2025-11-01", new[] { "Acid Rap" })]
    public async Task Narrow_the_backlog(string query, string[] titles)
    {
        using var client = await BacklogAsync();

        Assert.Equal(titles, await TitlesAsync(client, query));
    }

    /// <summary>
    /// Part of an artist, a title or a Recommender, ignoring case, and across
    /// them, so "nas illmatic" finds what it says.
    /// </summary>
    [Theory]
    [InlineData("q=nas", new[] { "Illmatic" })]
    [InlineData("q=RAP", new[] { "Acid Rap" })]
    [InlineData("q=mom", new[] { "Dummy" })]
    [InlineData("q=nas%20illmatic", new[] { "Illmatic" })]
    [InlineData("q=%20head%20", new[] { "My Iron Lung", "Dummy" })]
    [InlineData("q=50%25", new string[0])]
    [InlineData("q=Tyler,%20The", new string[0])]
    public async Task Search_the_backlog(string query, string[] titles)
    {
        using var client = await BacklogAsync();

        Assert.Equal(titles, await TitlesAsync(client, query));
    }

    // Text ignores case and an empty value is the lowest. A tie is broken by
    // the date added, oldest first, whichever way the sort runs. Only the
    // priority sort puts priority anywhere in particular.
    [Theory]
    [InlineData("sort=-priority", new[] { "My Iron Lung", "Acid Rap", "Dummy", "Illmatic" })]
    [InlineData("sort=priority", new[] { "Dummy", "Illmatic", "My Iron Lung", "Acid Rap" })]
    [InlineData("sort=artist", new[] { "Acid Rap", "Illmatic", "Dummy", "My Iron Lung" })]
    [InlineData("sort=-artist", new[] { "My Iron Lung", "Dummy", "Illmatic", "Acid Rap" })]
    [InlineData("sort=title", new[] { "Acid Rap", "Dummy", "Illmatic", "My Iron Lung" })]
    [InlineData("sort=-title", new[] { "My Iron Lung", "Illmatic", "Dummy", "Acid Rap" })]
    [InlineData("sort=type", new[] { "Dummy", "Illmatic", "My Iron Lung", "Acid Rap" })]
    [InlineData("sort=-type", new[] { "Acid Rap", "My Iron Lung", "Dummy", "Illmatic" })]
    [InlineData("sort=released", new[] { "My Iron Lung", "Illmatic", "Dummy", "Acid Rap" })]
    [InlineData("sort=-released", new[] { "Acid Rap", "Dummy", "Illmatic", "My Iron Lung" })]
    [InlineData("sort=genre", new[] { "My Iron Lung", "Illmatic", "Acid Rap", "Dummy" })]
    [InlineData("sort=-genre", new[] { "Dummy", "Illmatic", "Acid Rap", "My Iron Lung" })]
    [InlineData("sort=recommender", new[] { "My Iron Lung", "Acid Rap", "Illmatic", "Dummy" })]
    [InlineData("sort=-recommender", new[] { "Dummy", "Illmatic", "Acid Rap", "My Iron Lung" })]
    [InlineData("sort=recommended", new[] { "My Iron Lung", "Acid Rap", "Dummy", "Illmatic" })]
    [InlineData("sort=-recommended", new[] { "Illmatic", "Dummy", "Acid Rap", "My Iron Lung" })]
    public async Task Sort_the_backlog(string query, string[] titles)
    {
        using var client = await BacklogAsync();

        Assert.Equal(titles, await TitlesAsync(client, query));
    }

    [Theory]
    [InlineData("rating=9", "rating")]
    [InlineData("reviewed=maybe", "reviewed")]
    [InlineData("priority=maybe", "priority")]
    [InlineData("added=2026-01-01..", "added")]
    [InlineData("recommended=2026", "recommended")]
    [InlineData("recommended=2025-02-30..", "recommended")]
    [InlineData("genre=", "genre")]
    [InlineData("q=", "q")]
    [InlineData("q=%20", "q")]
    [InlineData("q=nas&q=mom", "q")]
    [InlineData("sort=rating", "sort")]
    [InlineData("sort=added", "sort")]
    public async Task Reject_a_parameter_it_does_not_understand(string query, string parameter)
    {
        using var client = await BacklogAsync();

        var response = await client.GetAsync($"/api/backlog?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(parameter, out _));
    }

    /// <summary>Someone else's Review of a Project is not this reviewer's.</summary>
    [Fact]
    public async Task Count_only_the_users_own_review_as_reviewed()
    {
        using var client = await BacklogAsync();
        using var someoneElse = Client(_connectionString!, "7c9e4a11-0000-4000-8000-000000000abc");
        (await someoneElse.PostAsJsonAsync("/api/reviews", NewReview.Of(Dummy))).EnsureSuccessStatusCode();

        Assert.Equal(["Acid Rap", "Dummy"], await TitlesAsync(client, "reviewed=no"));
    }

    private async Task<HttpClient> BacklogAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        var clock = new FixedClock(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var client = Client(_connectionString, AmbrosiaApiFactory.DefaultUserId, clock);

        (ProjectCandidate Candidate, string? Recommender, int Month, bool Priority, string? Recommended)[] added =
        [
            (Dummy, "Mom", 1, false, "2025-12-25"),
            (MyIronLung, null, 2, true, null),
            (Illmatic, "bob", 3, false, "2026-02-20"),
            (AcidRap, "A friend", 4, true, "2025-11-01"),
        ];

        foreach (var (candidate, recommender, month, priority, recommended) in added)
        {
            clock.Now = new DateTimeOffset(2026, month, 1, 12, 0, 0, TimeSpan.Zero);
            (await client.PostAsJsonAsync(
                    "/api/backlog", NewBacklogEntry.Of(candidate, recommender, priority, recommended)))
                .EnsureSuccessStatusCode();
        }

        foreach (var candidate in new[] { MyIronLung, Illmatic })
        {
            (await client.PostAsJsonAsync("/api/reviews", NewReview.Of(candidate))).EnsureSuccessStatusCode();
        }

        return client;
    }

    private static async Task<string[]> TitlesAsync(HttpClient client, string query) =>
        TitlesOf(await client.ListBacklogAsync(query));

    private static async Task<string[]> IdsAsync(HttpClient client, string query) =>
        [.. (await client.ListBacklogAsync(query)).Select(entry => entry.GetProperty("id").GetString()!)];

    private static string[] TitlesOf(JsonElement[] entries) =>
        [.. entries.Select(entry => entry.GetProperty("project").GetProperty("title").GetString()!)];

    private static async Task<(JsonElement[] Items, int Total)> PageOf(HttpClient client, string query)
    {
        var page = await client.GetFromJsonAsync<JsonElement>($"/api/backlog?{query}");

        return ([.. page.GetProperty("items").EnumerateArray()], page.GetProperty("total").GetInt32());
    }

    /// <summary>
    /// <paramref name="count"/> entries added in one instant, every third by
    /// Mom, so only the final tiebreak orders them.
    /// </summary>
    private async Task<HttpClient> ManyAsync(int count, int priorities = 0)
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        var client = Client(
            _connectionString,
            AmbrosiaApiFactory.DefaultUserId,
            new FixedClock(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)));

        for (var i = 0; i < count; i++)
        {
            (await client.PostAsJsonAsync(
                    "/api/backlog",
                    NewBacklogEntry.Of(Candidate($"Tape {i:00}"), i % 3 == 0 ? "Mom" : "bob")))
                .EnsureSuccessStatusCode();
        }

        for (var i = 0; i < priorities; i++)
        {
            (await client.PostAsJsonAsync(
                    "/api/backlog", NewBacklogEntry.Of(Candidate($"Priority {i}"), priority: true)))
                .EnsureSuccessStatusCode();
        }

        return client;
    }

    private static ProjectCandidate Candidate(string title) => new()
    {
        MusicBrainzId = Guid.NewGuid(),
        Artist = "Various",
        Title = title,
        PrimaryType = "Album",
        Genres = [],
    };

    private HttpClient Client(string connectionString, string userId, TimeProvider? time = null)
    {
        var factory = new AmbrosiaApiFactory(connectionString, userId, time: time);
        _factories.Add(factory);
        return factory.CreateClient();
    }

    public void Dispose()
    {
        foreach (var factory in _factories)
        {
            factory.Dispose();
        }
    }
}
