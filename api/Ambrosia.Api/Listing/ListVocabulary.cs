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
/// the sort when none is given, and what breaks a tie. A list declares one of
/// these and nothing else; reading, refusing and applying the parameters are
/// the same for every list, so the browser's URL and the API request share one
/// vocabulary (ADR-0011) however many lists there are.
///
/// Every parameter is given at most once. Nothing passes silently: an unknown
/// parameter, a repeated one or a value that does not parse is an error naming
/// that parameter, because typed binding would drop it and a bookmark would
/// quietly show the wrong list.
///
/// On the wire a sort is one key, ascending, or descending with a leading
/// <c>-</c>.
/// </summary>
public sealed class ListVocabulary<T>
{
    public const string SortParameter = "sort";

    private readonly Dictionary<string, ListFilter<T>> _filters;
    private readonly Dictionary<string, ListSort<T>> _sorts;
    private readonly (ListSort<T> Sort, bool Descending) _defaultSort;
    private readonly (Expression<Func<T, object?>> By, bool Descending) _tiebreak;

    /// <param name="filters">In the order the contract lists them.</param>
    /// <param name="sorts">In the order the contract and its errors list them.</param>
    /// <param name="defaultSort">The sort when none is given, as the wire writes it.</param>
    /// <param name="tiebreak">
    /// The last ordering under every sort, so the order never depends on how
    /// the database happened to read the rows.
    /// </param>
    /// <param name="sortNote">Anything the sort's description must add, such as how yes and no compare.</param>
    public ListVocabulary(
        IReadOnlyList<ListFilter<T>> filters,
        IReadOnlyList<ListSort<T>> sorts,
        string defaultSort,
        (Expression<Func<T, object?>> By, bool Descending) tiebreak,
        string? sortNote = null)
    {
        Filters = filters;
        Sorts = sorts;
        _filters = filters.ToDictionary(filter => filter.Name);
        _sorts = sorts.ToDictionary(sort => sort.Key);
        _defaultSort = ParseSort(defaultSort)
            ?? throw new ArgumentException($"'{defaultSort}' is not one of the list's sorts.", nameof(defaultSort));
        _tiebreak = tiebreak;
        SortDescription =
            $"One key, {OneOf(sorts.Select(sort => sort.Key))}, ascending; a leading - means descending."
            + (sortNote is null ? string.Empty : $" {sortNote}")
            + $" Defaults to {defaultSort}.";
    }

    public IReadOnlyList<ListFilter<T>> Filters { get; }

    public IReadOnlyList<ListSort<T>> Sorts { get; }

    public string SortDescription { get; }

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
        foreach (var (name, values) in parameters)
        {
            if (!_filters.ContainsKey(name) && !(sortable && name == SortParameter))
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
    /// The parameters as one change to a query. Only for parameters
    /// <see cref="Validate"/> has passed: anything else is a bug, not a
    /// caller's mistake.
    /// </summary>
    public Action<ISpecificationBuilder<T>> Read(IReadOnlyDictionary<string, string[]> parameters)
    {
        var narrowings = parameters
            .Where(parameter => parameter.Key != SortParameter)
            .Select(parameter => _filters[parameter.Key].Parse(parameter.Value[0])!)
            .ToArray();
        var (sort, descending) = parameters.TryGetValue(SortParameter, out var sorts)
            ? ParseSort(sorts[0])!.Value
            : _defaultSort;

        return query =>
        {
            foreach (var narrow in narrowings)
            {
                narrow(query);
            }

            var ordered = descending ? query.OrderByDescending(sort.By) : query.OrderBy(sort.By);

            foreach (var (by, thenDescending) in sort.Then.Append(_tiebreak))
            {
                ordered = thenDescending ? ordered.ThenByDescending(by) : ordered.ThenBy(by);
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
