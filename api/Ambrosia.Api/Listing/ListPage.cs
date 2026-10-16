namespace Ambrosia.Api.Listing;

/// <summary>
/// What a paged list sends, whichever list it is (ADR-0015): one page's rows,
/// and how many rows match the filters and search across every page. A page
/// past the end has no rows but the real total, so a caller can work out where
/// the last page is.
/// </summary>
public sealed record ListPage<TItem>(IReadOnlyList<TItem> Items, int Total);
