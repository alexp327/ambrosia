using System.Net;
using System.Text.Json;
using System.Web;
using Ambrosia.Api.Catalog;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Tests.Harness;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ambrosia.Api.Tests.Catalog;

/// <summary>
/// Which album comes first, and that typed text stays text. The catalogue's own
/// order puts tributes and namesakes above the album somebody meant, so this
/// application re-orders its answer; ADR-0009, as amended, allows that and the
/// query's escaping to be asserted here, and nothing else about the query.
///
/// Answers are canned, in the order MusicBrainz would send them. How well the
/// real one ranks is checked by hand, because its data changes.
/// </summary>
public sealed class CatalogSearchRankingTests
{
    private sealed record Group(string Artist, string Title, int Releases);

    private static readonly Group InRainbows = new("Radiohead", "In Rainbows", 20);

    [Theory]
    [InlineData("radiohead in rainbows")]
    [InlineData("in rainbows radiohead")]
    [InlineData("Radiohead - In Rainbows")]
    public async Task Artist_and_title_in_either_order_put_that_album_first(string query)
    {
        var found = await SearchAsync(
            query,
            new("Various Artists", "Radiohead in Rainbows", 1),
            new("Radiohead", "In Rainbows: From the Basement", 90),
            new("Radiohead", "In Rainbows", 1),
            InRainbows);

        // The one with the most releases leads its namesakes; a title that is
        // the whole search comes after both, and everything else after that.
        Assert.Equal(
            [
                InRainbows,
                new("Radiohead", "In Rainbows", 1),
                new("Various Artists", "Radiohead in Rainbows", 1),
                new("Radiohead", "In Rainbows: From the Basement", 90),
            ],
            found);
    }

    [Fact]
    public async Task A_title_alone_puts_its_most_released_album_first()
    {
        var found = await SearchAsync(
            "in rainbows",
            new("Somebody Else", "In Rainbows", 1),
            new("Vitamin String Quartet", "Strung Out on In Rainbows", 3),
            InRainbows);

        Assert.Equal(InRainbows, found[0]);
    }

    [Fact]
    public async Task An_artist_alone_puts_their_most_released_album_first()
    {
        var damn = new Group("Kendrick Lamar", "DAMN.", 24);

        var found = await SearchAsync(
            "kendrick lamar",
            new("kiddo", "Kendrick lamar", 1),
            new("Kendrick Lamar", "Kendrick Lamar", 2),
            damn);

        Assert.Equal(damn, found[0]);
    }

    /// <summary>Nobody types an album the way its sleeve prints it.</summary>
    [Theory]
    [InlineData("sigur ros agaetis byrjun", "Sigur Rós", "Ágaetis byrjun")]
    [InlineData("strokes is this it", "The Strokes", "Is This It")]
    [InlineData("is this it the strokes", "The Strokes", "Is This It")]
    [InlineData("ACDC back in black", "AC/DC", "Back in Black")]
    [InlineData("whats going on marvin gaye", "Marvin Gaye", "What’s Going On")]
    [InlineData("kendrick lamar good kid maad city", "Kendrick Lamar", "good kid, m.A.A.d city")]
    [InlineData("кино группа крови", "Кино", "Группа крови")]
    public async Task Case_accents_punctuation_and_a_leading_the_do_not_matter(
        string query, string artist, string title)
    {
        var meant = new Group(artist, title, 5);

        var found = await SearchAsync(query, new("Various Artists", $"A Tribute to {title}", 9), meant);

        Assert.Equal(meant, found[0]);
    }

    [Fact]
    public async Task What_matches_nothing_exactly_stays_in_the_catalogues_order()
    {
        Group[] sent = [new("Nas", "Illmatic XX", 2), new("Nas", "Illmatic", 30), new("Nas", "Illmatic Live", 9)];

        Assert.Equal(sent, await SearchAsync("nas illmatic 1994", sent));
    }

    [Fact]
    public async Task A_title_made_only_of_symbols_is_found_by_them()
    {
        var untitled = new Group("Sigur Rós", "( )", 12);

        var found = await SearchAsync("( )", new("( )", "( )", 1), new("Low High Low", "( )", 1), untitled);

        Assert.Equal(untitled, found[0]);
    }

    /// <summary>
    /// "÷" has no letters to compare, which must not make "Ed Sheeran ÷" look
    /// like the whole of what was typed.
    /// </summary>
    [Fact]
    public async Task A_title_made_only_of_symbols_does_not_lead_every_search_for_its_artist()
    {
        var plus = new Group("Ed Sheeran", "Loop Pedal", 40);

        var found = await SearchAsync("ed sheeran", new("Ed Sheeran", "÷", 30), plus);

        Assert.Equal(plus, found[0]);
    }

    [Fact]
    public async Task The_album_meant_is_found_however_far_down_and_the_list_stays_short()
    {
        var lookalikes = Enumerable.Range(1, 60).Select(n => new Group("Tribute", $"In Rainbows {n}", 1));

        var found = await SearchAsync("radiohead in rainbows", [.. lookalikes, InRainbows]);

        Assert.Equal(InRainbows, found[0]);
        Assert.Equal(25, found.Count);
    }

    /// <summary>
    /// Every word must match the artist or the title; failing that, the title
    /// search alone still answers, so a typo finds something. The first half is
    /// quoted and the second is not, so each is escaped its own way.
    /// </summary>
    [Theory]
    [InlineData(
        "Moby Play",
        """((artist:"Moby" OR releasegroup:"Moby") AND (artist:"Play" OR releasegroup:"Play"))^10 OR releasegroup:(moby play)""")]
    [InlineData(
        "cats AND dogs",
        """((artist:"cats" OR releasegroup:"cats") AND (artist:"AND" OR releasegroup:"AND") AND (artist:"dogs" OR releasegroup:"dogs"))^10 OR releasegroup:(cats and dogs)""")]
    [InlineData(
        """AC/DC a"b\c""",
        """((artist:"AC/DC" OR releasegroup:"AC/DC") AND (artist:"a\"b\\c" OR releasegroup:"a\"b\\c"))^10 OR releasegroup:(ac\/dc a\"b\\c)""")]
    [InlineData(
        "title:x* (y)~2 what?",
        """((artist:"title:x*" OR releasegroup:"title:x*") AND (artist:"(y)~2" OR releasegroup:"(y)~2") AND (artist:"what?" OR releasegroup:"what?"))^10 OR releasegroup:(title\:x\* \(y\)\~2 what\?)""")]
    // Punctuation standing alone matches nothing, so requiring it would.
    [InlineData(
        "björk - & 椎名林檎",
        """((artist:"björk" OR releasegroup:"björk") AND (artist:"椎名林檎" OR releasegroup:"椎名林檎"))^10 OR releasegroup:(björk 椎名林檎)""")]
    // Nothing but punctuation is still somebody's title.
    [InlineData("( )", """artist:"( )" OR releasegroup:"( )" """)]
    [InlineData("""??"\""", """artist:"??\"\\" OR releasegroup:"??\"\\" """)]
    public async Task What_was_typed_reaches_the_catalogue_as_text_and_never_as_syntax(string typed, string expected)
    {
        var transport = new StubTransport(StubTransport.Answering(HttpStatusCode.OK, """{ "release-groups": [] }"""));

        var result = await Catalogue(transport).SearchAsync(typed, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var sent = Assert.Single(transport.Requests).RequestUri!.Query;
        Assert.Equal(expected.TrimEnd(), HttpUtility.ParseQueryString(sent)["query"]);
    }

    private static async Task<IReadOnlyList<Group>> SearchAsync(string query, params Group[] answer)
    {
        var json = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["release-groups"] = answer.Select(group => new Dictionary<string, object>
            {
                // The releases travel in the identifier as well, so what comes
                // back can be told from its namesakes.
                ["id"] = new Guid(group.Releases, 0, 0, new byte[8]),
                ["title"] = group.Title,
                ["count"] = group.Releases,
                ["artist-credit"] = new[] { new { name = group.Artist } },
            }),
        });

        var transport = new StubTransport(StubTransport.Answering(HttpStatusCode.OK, json));
        var result = await Catalogue(transport).SearchAsync(query, CancellationToken.None);

        return [.. result.Value.Select(candidate => new Group(
            candidate.Artist,
            candidate.Title,
            BitConverter.ToInt32(candidate.MusicBrainzId.ToByteArray())))];
    }

    private static MusicBrainzCatalog Catalogue(StubTransport transport) => new(
        new HttpClient(transport) { BaseAddress = new Uri("https://catalogue.test/") },
        new MemoryCache(new MemoryCacheOptions()),
        new CatalogOptions(),
        NullLogger<MusicBrainzCatalog>.Instance);
}
