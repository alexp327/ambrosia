using System.Net.Http.Json;
using System.Text.Json;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// Every list is paged (ADR-0015), so a test that wants a list's rows asks for
/// the first page at the largest size, which holds everything a test saves.
/// </summary>
public static class ListPages
{
    /// <summary>The first page at the largest size: the whole list, for any test.</summary>
    public const string Whole = "page=1&size=500";

    /// <summary>The Reviews list's rows on the first page, narrowed and sorted as <paramref name="query"/> says.</summary>
    public static async Task<JsonElement[]> ListReviewsAsync(this HttpClient client, string query = "")
    {
        var page = await client.GetFromJsonAsync<JsonElement>(
            $"/api/reviews?{Whole}{(query.Length == 0 ? string.Empty : $"&{query}")}");

        return [.. page.GetProperty("items").EnumerateArray()];
    }

    /// <summary>The Backlog's entries on the first page, narrowed and sorted as <paramref name="query"/> says.</summary>
    public static async Task<JsonElement[]> ListBacklogAsync(this HttpClient client, string query = "")
    {
        var page = await client.GetFromJsonAsync<JsonElement>(
            $"/api/backlog?{Whole}{(query.Length == 0 ? string.Empty : $"&{query}")}");

        return [.. page.GetProperty("items").EnumerateArray()];
    }
}
