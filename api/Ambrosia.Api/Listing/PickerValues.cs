namespace Ambrosia.Api.Listing;

public static class PickerValues
{
    /// <summary>
    /// Each value once, in the order a list sorts the field: ignoring case,
    /// keeping a leading "The". Ties on case are broken ordinally, so the order
    /// is the same every time. Every list's picker values are ordered this way,
    /// so a chip's options read as the rows they pick do.
    /// </summary>
    public static string[] InListOrder(IEnumerable<string> values) =>
    [
        .. values
            .Distinct(StringComparer.Ordinal)
            .OrderBy(value => value.ToLowerInvariant(), StringComparer.Ordinal)
            .ThenBy(value => value, StringComparer.Ordinal),
    ];
}
