using System.Net;
using Ambrosia.Api.Catalog;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Tests.Harness;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ambrosia.Api.Tests.Catalog;

/// <summary>
/// A judgment the catalogue implementation makes about an answer, rather than
/// merely translating it: which of a release's tags are genres. The other is
/// which result comes first, in <see cref="CatalogSearchRankingTests"/>. The rest
/// is parsing, and asserting parsing would only restate it.
/// </summary>
public sealed class CatalogCandidateTests
{
    /// <summary>
    /// Real tags from a real release-group. Anyone may type one, so they arrive
    /// with the votes they got, and most of these are not genres at all.
    /// </summary>
    private const string TaggedResult =
        """
        {
          "release-groups": [
            {
              "id": "28298e2c-4d70-3eed-a0f5-a3280c662b3d",
              "score": 100,
              "title": "Illmatic",
              "artist-credit": [{ "name": "Nas" }],
              "tags": [
                { "count": 12, "name": "hip hop" },
                { "count": 10, "name": "east coast hip hop" },
                { "count": 1, "name": "drugs" },
                { "count": 1, "name": "male vocalist" },
                { "count": 0, "name": "winter" }
              ]
            }
          ]
        }
        """;

    [Fact]
    public async Task Only_tags_several_people_voted_for_become_genres()
    {
        var catalogue = Catalogue(StubTransport.Answering(HttpStatusCode.OK, TaggedResult));

        var result = await catalogue.SearchAsync("Illmatic", CancellationToken.None);

        var candidate = Assert.Single(result.Value);
        // A genre nobody agrees on is not a genre, and "winter" is not one at all.
        Assert.Equal(["hip hop", "east coast hip hop"], candidate.Genres);
    }

    private static MusicBrainzCatalog Catalogue(Func<HttpResponseMessage> answer)
    {
        var options = new CatalogOptions();
        var client = new HttpClient(new StubTransport(answer))
        {
            BaseAddress = new Uri("https://catalogue.test/"),
        };

        return new MusicBrainzCatalog(
            client,
            new MemoryCache(new MemoryCacheOptions()),
            options,
            NullLogger<MusicBrainzCatalog>.Instance);
    }
}
