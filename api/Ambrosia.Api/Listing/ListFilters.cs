using System.Globalization;
using System.Linq.Expressions;
using System.Text;
using Ardalis.Specification;

namespace Ambrosia.Api.Listing;

/// <summary>
/// The kinds of filter more than one list has, each over whichever field a
/// list points it at. A list declares its filters by naming the field; the
/// wire format and the query each kind runs are written once, here.
/// </summary>
public static class ListFilters
{
    /// <summary>
    /// Which of a text field's values a row may have, or must not have,
    /// compared exactly as stored: an Artist is the whole credit, so a
    /// collaboration is not its members, and "Bob" is not "bob". A field with
    /// no value has none to list, so "is not" keeps it.
    /// </summary>
    public static ListFilter<T> Exact<T>(
        string name,
        Expression<Func<T, string?>> field,
        bool emptyAllowed,
        string description,
        Func<string, string> malformed) =>
        new(
            name,
            description,
            value => TextFilter.Parse(value, emptyAllowed) is { } filter
                ? query => query.Where(Splice.Into(
                    field,
                    filter.Excluding
                        ? (Expression<Func<string?, bool>>)(text => !filter.Values.Contains(text!))
                        : text => filter.Values.Contains(text!)))
                : null,
            malformed);

    /// <summary>
    /// <see cref="Exact"/> over a field with several values, like a Project's
    /// genres: a row matches when any of its values is listed, and "is not"
    /// keeps a row with none of them, including one with no values at all.
    /// </summary>
    public static ListFilter<T> Among<T>(
        string name,
        Expression<Func<T, List<string>>> field,
        string description,
        Func<string, string> malformed) =>
        new(
            name,
            description,
            value => TextFilter.Parse(value, emptyAllowed: false) is { } filter
                ? query => query.Where(Splice.Into(
                    field,
                    filter.Excluding
                        ? (Expression<Func<List<string>, bool>>)(values => !values.Any(one => filter.Values.Contains(one)))
                        : values => values.Any(one => filter.Values.Contains(one))))
                : null,
            malformed);

    /// <summary>
    /// One value, matched as part of the field and ignoring case, because a
    /// reviewer remembers a name in part. Contains rather than LIKE, so a "%"
    /// or "_" in what was typed is itself and not a wildcard.
    /// </summary>
    public static ListFilter<T> Containing<T>(
        string name,
        Expression<Func<T, string>> field,
        string description,
        Func<string, string> malformed) =>
        new(
            name,
            description,
            value =>
            {
                if (TextFilter.Parse(value, emptyAllowed: false) is not { Values.Count: 1 } filter)
                {
                    return null;
                }

                var part = filter.Values[0].ToLower();

                return query => query.Where(Splice.Into(
                    field,
                    filter.Excluding
                        ? (Expression<Func<string, bool>>)(text => !text.ToLower().Contains(part))
                        : text => text.ToLower().Contains(part)));
            },
            malformed);

    /// <summary>
    /// A range of years over a partial date ("1994", "1994-09", "1994-09-13").
    /// The year is its first four characters, compared as text: four digits
    /// order the same either way. A row with no date has no year in any range.
    /// </summary>
    public static ListFilter<T> Years<T>(
        string name,
        Expression<Func<T, string?>> partialDate,
        string description,
        Func<string, string> malformed) =>
        new(
            name,
            description,
            value =>
            {
                if (Ranges.Years(value) is not { } range)
                {
                    return null;
                }

                return query =>
                {
                    if (range.From is { } fromYear)
                    {
                        var from = fromYear.ToString("D4", CultureInfo.InvariantCulture);
                        query.Where(Splice.Into(
                            partialDate,
                            date => date != null && string.Compare(date.Substring(0, 4), from) >= 0));
                    }

                    if (range.To is { } toYear)
                    {
                        var to = toYear.ToString("D4", CultureInfo.InvariantCulture);
                        query.Where(Splice.Into(
                            partialDate,
                            date => date != null && string.Compare(date.Substring(0, 4), to) <= 0));
                    }
                };
            },
            malformed);

    /// <summary>
    /// A range of days, each end included. A row with no day, like an entry
    /// with no Date Recommended, is in no range.
    /// </summary>
    public static ListFilter<T> Dates<T>(
        string name,
        Expression<Func<T, DateOnly?>> field,
        string description,
        Func<string, string> malformed) =>
        new(
            name,
            description,
            value =>
            {
                if (Ranges.Dates(value) is not { } range)
                {
                    return null;
                }

                return query =>
                {
                    if (range.From is { } from)
                    {
                        query.Where(Splice.Into(field, date => date >= from));
                    }

                    if (range.To is { } to)
                    {
                        query.Where(Splice.Into(field, date => date <= to));
                    }
                };
            },
            malformed);

    /// <summary>
    /// <see cref="Dates"/> over an instant, written as the same whole days. A
    /// day runs midnight to midnight UTC: the server has no other calendar, so
    /// something added late in a reviewer's evening west of Greenwich falls on
    /// the next day here.
    /// </summary>
    public static ListFilter<T> Days<T>(
        string name,
        Expression<Func<T, DateTimeOffset>> field,
        string description,
        Func<string, string> malformed) =>
        new(
            name,
            description,
            value =>
            {
                if (Ranges.Dates(value) is not { } range)
                {
                    return null;
                }

                return query =>
                {
                    if (range.From is { } from)
                    {
                        var start = StartOf(from);
                        query.Where(Splice.Into(field, instant => instant >= start));
                    }

                    if (range.To is { } to)
                    {
                        var end = StartOf(to.AddDays(1));
                        query.Where(Splice.Into(field, instant => instant < end));
                    }
                };
            },
            malformed);

    /// <summary>
    /// Free text, found anywhere in the field and ignoring case, for a search
    /// box rather than a chip: what was typed, trimmed, with no "is not" and no
    /// escapes, so a comma, a "!" or a "%" is itself. A list that searches
    /// several fields joins them into one, so a search can span them ("nas
    /// illmatic"). Nothing but space is malformed: a box left empty is left
    /// out of the URL instead.
    /// </summary>
    public static ListFilter<T> Search<T>(string name, Expression<Func<T, string>> text, string description) =>
        new(
            name,
            description,
            value =>
            {
                var part = value.Trim().ToLower();

                return part.Length == 0
                    ? null
                    : query => query.Where(Splice.Into(text, searched => searched.ToLower().Contains(part)));
            },
            _ => "Search for some text, or leave the search out.");

    private static DateTimeOffset StartOf(DateOnly day) =>
        new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    /// <summary>
    /// <c>yes</c> or <c>no</c>, and nothing else. There is no "is not",
    /// because "is not yes" is just "no".
    /// </summary>
    public static ListFilter<T> YesNo<T>(string name, Expression<Func<T, bool>> field, string description) =>
        new(
            name,
            description,
            value => Listing.YesNo.Parse(value) is { } wanted
                ? query => query.Where(Splice.Into(field, flag => flag == wanted))
                : null,
            value => $"'{value}' is not a yes or no filter. Use yes or no.");
}

/// <summary>
/// Which of a text field's values a row may have, or must not have.
///
/// On the wire: values separated by commas, with a leading <c>!</c> for "is
/// not". Names have commas in them ("Tyler, The Creator") and can open with
/// "!" ("!!!"), so a backslash escapes a comma, a "!" or another backslash.
/// An empty value is the empty field, which is how a Recommender's "none" is
/// written; where a field is never empty, it is malformed.
///
/// A filter that matches part of a field is written the same way, escapes and
/// all, so the browser has one rule to write and the list one to read.
/// </summary>
public sealed record TextFilter(bool Excluding, IReadOnlyList<string> Values)
{
    public static TextFilter? Parse(string value, bool emptyAllowed)
    {
        var excluding = value.StartsWith('!');
        var values = new List<string>();
        var current = new StringBuilder();

        for (var i = excluding ? 1 : 0; i < value.Length; i++)
        {
            switch (value[i])
            {
                case '\\' when i + 1 < value.Length && value[i + 1] is ',' or '!' or '\\':
                    current.Append(value[++i]);
                    break;
                case '\\':
                    return null;
                case ',':
                    values.Add(current.ToString());
                    current.Clear();
                    break;
                default:
                    current.Append(value[i]);
                    break;
            }
        }

        values.Add(current.ToString());

        return emptyAllowed || values.All(text => text.Length > 0) ? new TextFilter(excluding, values) : null;
    }
}

/// <summary>
/// One end of a range or both, each end in it: a year (<c>1990..1999</c>) or
/// a date (<c>2026-01-01..2026-03-31</c>). Either end may be left open
/// (<c>1990..</c>, <c>..1999</c>), not both. There is no "is not": outside a
/// range is two ranges, and no chip is two ranges.
///
/// A year is four digits and a date is <c>YYYY-MM-DD</c>, a whole day, because
/// that is how the URL writes them and anything else is a mistake to report.
/// </summary>
public sealed record Range<T>(T? From, T? To)
    where T : struct, IComparable<T>
{
    public static Range<T>? Parse(string value, Func<string, T?> parseEnd)
    {
        var bounds = value.Split("..");

        if (bounds.Length != 2 || (bounds[0].Length == 0 && bounds[1].Length == 0))
        {
            return null;
        }

        var from = bounds[0].Length == 0 ? null : parseEnd(bounds[0]);
        var to = bounds[1].Length == 0 ? null : parseEnd(bounds[1]);

        var malformed = (bounds[0].Length > 0 && from is null)
            || (bounds[1].Length > 0 && to is null)
            || (from is not null && to is not null && from.Value.CompareTo(to.Value) > 0);

        return malformed ? null : new Range<T>(from, to);
    }
}

public static class Ranges
{
    public static Range<int>? Years(string value) => Range<int>.Parse(value, Year);

    public static Range<DateOnly>? Dates(string value) => Range<DateOnly>.Parse(value, Date);

    private static int? Year(string value) =>
        value.Length == 4 && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            ? year
            : null;

    private static DateOnly? Date(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
}

public static class YesNo
{
    public static bool? Parse(string value) => value switch
    {
        "yes" => true,
        "no" => false,
        _ => null,
    };
}

/// <summary>
/// A list's query is over its rows and a filter's rule is about one field, so
/// the rule is spliced in where the query reaches that field rather than
/// written out again for every list. The result is one expression, as if it
/// had been written by hand, so the database sees nothing different.
/// </summary>
public static class Splice
{
    public static Expression<Func<T, TResult>> Into<T, TValue, TResult>(
        Expression<Func<T, TValue>> field,
        Expression<Func<TValue, TResult>> rule)
    {
        var body = new Substitute(rule.Parameters[0], field.Body).Visit(rule.Body);

        return Expression.Lambda<Func<T, TResult>>(body, field.Parameters);
    }

    private sealed class Substitute(ParameterExpression parameter, Expression replacement) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == parameter ? replacement : node;
    }
}
