using System.Globalization;
using System.Linq.Expressions;
using Ardalis.Specification;

namespace Ambrosia.Api.Listing;

/// <summary>
/// One query parameter a list can be narrowed by. <see cref="Parse"/> is the
/// whole of its rule: a value it turns into nothing is malformed, and a value
/// it turns into something is a change to the list's query. The validator and
/// the handler both ask it, so the two can never disagree about what parses.
/// </summary>
/// <param name="Name">The parameter, as the URL and the API both spell it.</param>
/// <param name="Description">What the contract says the parameter takes.</param>
/// <param name="Parse">The value's narrowing, or null when it does not parse.</param>
/// <param name="Malformed">What to tell a caller whose value did not parse.</param>
public sealed record ListFilter<T>(
    string Name,
    string Description,
    Func<string, Action<ISpecificationBuilder<T>>?> Parse,
    Func<string, string> Malformed);

/// <summary>
/// One key a list can be sorted by. <see cref="By"/> runs whichever way the
/// caller asks; <see cref="Then"/> are orderings within one value of it that
/// hold whichever way it runs, like a discography within one artist.
/// </summary>
public sealed record ListSort<T>(string Key, Expression<Func<T, object?>> By)
{
    public IReadOnlyList<(Expression<Func<T, object?>> By, bool Descending)> Then { get; init; } = [];
}

/// <summary>
/// Everything a list's query string may say: which filters, which sort keys,
/// the sort when none is given, what breaks a tie, and whether it is paged. A
/// list declares one of these and nothing else; reading, refusing and applying
/// the parameters are the same for every list, so the browser's URL and the
/// API request share one vocabulary (ADR-0011) however many lists there are.
///
/// Every parameter is given at most once. Nothing passes silently: an unknown
/// parameter, a repeated one or a value that does not parse is an error naming
/// that parameter, because typed binding would drop it and a bookmark would
/// quietly show the wrong list.
///
/// On the wire a sort is one key, ascending, or descending with a leading
/// <c>-</c>. A paged list requires <c>page</c>, from 1, and <c>size</c>, one of
/// <see cref="PageSizes"/>, on every request (ADR-0015): there is no form of
/// it that reads the whole list. Every sort ends with the row's id, so the
/// order is total and no row repeats or goes missing between pages.
/// </summary>
public sealed class ListVocabulary<T>
{
    public const string SortParameter = "sort";

    public const string PageParameter = "page";

    public const string SizeParameter = "size";

    /// <summary>The page sizes the browser offers, and so the only ones the API takes (ADR-0015).</summary>
    public static IReadOnlyList<int> PageSizes { get; } = [25, 100, 500];

    /// <summary>
    /// The last page any list can be asked for, so that where a page starts
    /// fits in the offset the database takes, whatever the size.
    /// </summary>
    public static int LastPage { get; } = int.MaxValue / PageSizes[^1];

    public static string PageDescription { get; } =
        $"The page to read, from 1 to {LastPage}. Required. A page past the end has no items, and the real total.";

    public static string SizeDescription { get; } =
        $"How many rows a page holds: {OneOf(PageSizes.Select(Invariant))}. Required.";

    private readonly Dictionary<string, ListFilter<T>> _filters;
    private readonly Dictionary<string, ListSort<T>> _sorts;
    private readonly (ListSort<T> Sort, bool Descending) _defaultSort;
    private readonly (Expression<Func<T, object?>> By, bool Descending)[] _tiebreaks;

    /// <param name="filters">In the order the contract lists them.</param>
    /// <param name="sorts">In the order the contract and its errors list them.</param>
    /// <param name="defaultSort">The sort when none is given, as the wire writes it.</param>
    /// <param name="tiebreak">
    /// The ordering under every sort that a reader expects, such as the newest
    /// first among Reviews of one key.
    /// </param>
    /// <param name="id">
    /// The row's own id, the very last ordering under every sort. Nothing else
    /// is unique, so without it the database may read tied rows in a different
    /// order for each page, and a row would repeat or go missing.
    /// </param>
    /// <param name="paged">
    /// Whether the list requires <c>page</c> and <c>size</c>. Every list will,
    /// once the Backlog adopts paging (ADR-0015).
    /// </param>
    /// <param name="sortNote">Anything the sort's description must add, such as how yes and no compare.</param>
    public ListVocabulary(
        IReadOnlyList<ListFilter<T>> filters,
        IReadOnlyList<ListSort<T>> sorts,
        string defaultSort,
        (Expression<Func<T, object?>> By, bool Descending) tiebreak,
        Expression<Func<T, object?>> id,
        bool paged,
        string? sortNote = null)
    {
        Filters = filters;
        Sorts = sorts;
        Paged = paged;
        _filters = filters.ToDictionary(filter => filter.Name);
        _sorts = sorts.ToDictionary(sort => sort.Key);
        _defaultSort = ParseSort(defaultSort)
            ?? throw new ArgumentException($"'{defaultSort}' is not one of the list's sorts.", nameof(defaultSort));
        _tiebreaks = [tiebreak, (id, false)];
        SortDescription =
            $"One key, {OneOf(sorts.Select(sort => sort.Key))}, ascending; a leading - means descending."
            + (sortNote is null ? string.Empty : $" {sortNote}")
            + $" Defaults to {defaultSort}.";
    }

    public IReadOnlyList<ListFilter<T>> Filters { get; }

    public IReadOnlyList<ListSort<T>> Sorts { get; }

    public string SortDescription { get; }

    public bool Paged { get; }

    /// <summary>Every parameter that is wrong, each keyed by its own name.</summary>
    public void Validate(IReadOnlyDictionary<string, string[]> parameters, Action<string, string> fail) =>
        Validate(parameters, fail, sortable: true);

    /// <summary>
    /// As <see cref="Validate(IReadOnlyDictionary{string, string[]}, Action{string, string})"/>,
    /// for a use of the list that takes its filters and nothing else, such as a
    /// pick at random, where an order would mean nothing: a sort is refused
    /// like any parameter the list doesn't know.
    /// </summary>
    public void ValidateFilters(IReadOnlyDictionary<string, string[]> parameters, Action<string, string> fail) =>
        Validate(parameters, fail, sortable: false);

    private void Validate(IReadOnlyDictionary<string, string[]> parameters, Action<string, string> fail, bool sortable)
    {
        // A use of the list that takes only its filters takes no page either.
        var paged = sortable && Paged;

        if (paged)
        {
            foreach (var required in (string[])[PageParameter, SizeParameter])
            {
                if (!parameters.ContainsKey(required))
                {
                    fail(required, $"'{required}' is required: the list is only ever read a page at a time.");
                }
            }
        }

        foreach (var (name, values) in parameters)
        {
            if (paged && name is PageParameter or SizeParameter)
            {
                if (values.Length != 1)
                {
                    fail(name, $"'{name}' can only be given once.");
                }
                else if (name == PageParameter && ParsePage(values[0]) is null)
                {
                    fail(name, $"'{values[0]}' is not a page. Use a whole number from 1 to {LastPage}.");
                }
                else if (name == SizeParameter && ParseSize(values[0]) is null)
                {
                    fail(name, $"'{values[0]}' is not a page size. Use {OneOf(PageSizes.Select(Invariant))}.");
                }
            }
            else if (!_filters.ContainsKey(name) && !(sortable && name == SortParameter))
            {
                fail(
                    name,
                    sortable
                        ? $"'{name}' is not something the list can be filtered or sorted by."
                        : $"'{name}' is not something the list can be filtered by.");
            }
            else if (values.Length != 1)
            {
                fail(name, $"'{name}' can only be given once.");
            }
            else if (name == SortParameter && ParseSort(values[0]) is null)
            {
                fail(
                    name,
                    $"'{values[0]}' is not a sort. Use {OneOf(Sorts.Select(sort => sort.Key))}, with - for descending.");
            }
            else if (name != SortParameter && _filters[name].Parse(values[0]) is null)
            {
                fail(name, _filters[name].Malformed(values[0]));
            }
        }
    }

    /// <summary>
    /// The parameters as one change to a query: narrowed, sorted and, for a
    /// paged list, cut to the page. Only for parameters <see cref="Validate"/>
    /// has passed: anything else is a bug, not a caller's mistake.
    ///
    /// Counting a query ignores its page, so one specification gives both the
    /// page's rows and the total of every match.
    /// </summary>
    public Action<ISpecificationBuilder<T>> Read(IReadOnlyDictionary<string, string[]> parameters)
    {
        var narrowings = parameters
            .Where(parameter => parameter.Key is not (SortParameter or PageParameter or SizeParameter))
            .Select(parameter => _filters[parameter.Key].Parse(parameter.Value[0])!)
            .ToArray();
        var (sort, descending) = parameters.TryGetValue(SortParameter, out var sorts)
            ? ParseSort(sorts[0])!.Value
            : _defaultSort;
        var size = Paged ? ParseSize(parameters[SizeParameter][0])!.Value : 0;
        var skip = Paged ? (ParsePage(parameters[PageParameter][0])!.Value - 1) * size : 0;

        return query =>
        {
            foreach (var narrow in narrowings)
            {
                narrow(query);
            }

            var ordered = descending ? query.OrderByDescending(sort.By) : query.OrderBy(sort.By);

            foreach (var (by, thenDescending) in sort.Then.Concat(_tiebreaks))
            {
                ordered = thenDescending ? ordered.ThenByDescending(by) : ordered.ThenBy(by);
            }

            if (Paged)
            {
                query.Skip(skip).Take(size);
            }
        };
    }

    /// <summary>
    /// The filters as one narrowing, in no order. Only for parameters
    /// <see cref="ValidateFilters"/> has passed.
    /// </summary>
    public Action<ISpecificationBuilder<T>> Narrow(IReadOnlyDictionary<string, string[]> parameters)
    {
        var narrowings = parameters
            .Select(parameter => _filters[parameter.Key].Parse(parameter.Value[0])!)
            .ToArray();

        return query =>
        {
            foreach (var narrow in narrowings)
            {
                narrow(query);
            }
        };
    }

    /// <summary>Digits only: no sign, no space and no decimal point.</summary>
    private static int? ParsePage(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var page) && page >= 1 && page <= LastPage
            ? page
            : null;

    private static int? ParseSize(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var size) && PageSizes.Contains(size)
            ? size
            : null;

    private static string Invariant(int value) => value.ToString(CultureInfo.InvariantCulture);

    private (ListSort<T> Sort, bool Descending)? ParseSort(string value)
    {
        var descending = value.StartsWith('-');

        return _sorts.TryGetValue(descending ? value[1..] : value, out var sort) ? (sort, descending) : null;
    }

    private static string OneOf(IEnumerable<string> values)
    {
        var all = values.ToArray();

        return all.Length == 1 ? all[0] : $"{string.Join(", ", all[..^1])} or {all[^1]}";
    }
}
