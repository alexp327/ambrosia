using System.Text;

namespace Ambrosia.Import;

/// <summary>
/// Just enough CSV for a spreadsheet export: quoted fields, embedded commas,
/// doubled quotes, and newlines inside a quoted value — which reviews with
/// several paragraphs of notes certainly have.
///
/// Hand-rolled rather than a dependency, because it is thirty lines and this
/// tool is one-off: a package here would outlive the thing it was added for.
/// </summary>
public static class Csv
{
    /// <summary>
    /// Rows keyed by header. Header names are normalised — lowercased with
    /// everything but letters and digits removed — so "Date Reviewed",
    /// "date_reviewed" and "datereviewed" are the same column, which matters
    /// when the file came out of a spreadsheet somebody has been editing for
    /// years.
    /// </summary>
    public static IReadOnlyList<IReadOnlyDictionary<string, string>> Read(string text)
    {
        var rows = Split(text);

        if (rows.Count == 0)
        {
            return [];
        }

        var headers = rows[0].Select(Key).ToArray();

        return
        [
            .. rows.Skip(1)
                .Where(fields => fields.Any(field => !string.IsNullOrWhiteSpace(field)))
                .Select(fields => (IReadOnlyDictionary<string, string>)headers
                    .Select((header, index) => (header, value: index < fields.Count ? fields[index] : string.Empty))
                    .ToDictionary(pair => pair.header, pair => pair.value)),
        ];
    }

    public static string Key(string header) =>
        new([.. header.ToLowerInvariant().Where(char.IsLetterOrDigit)]);

    public static string Write(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(',', headers.Select(Quote)));

        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(',', row.Select(Quote)));
        }

        return builder.ToString();
    }

    /// <summary>
    /// Everything is quoted on the way out. A file the developer will open in a
    /// spreadsheet, edit by hand and feed back in is not the place to be clever
    /// about which values needed it.
    /// </summary>
    private static string Quote(string value) => $"\"{value.Replace("\"", "\"\"")}\"";

    private static List<List<string>> Split(string text)
    {
        var rows = new List<List<string>>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];

            if (quoted)
            {
                if (character != '"')
                {
                    field.Append(character);
                }
                else if (index + 1 < text.Length && text[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else
                {
                    quoted = false;
                }

                continue;
            }

            switch (character)
            {
                case '"':
                    quoted = true;
                    break;
                case ',':
                    fields.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    fields.Add(field.ToString());
                    field.Clear();
                    rows.Add(fields);
                    fields = [];
                    break;
                default:
                    field.Append(character);
                    break;
            }
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            rows.Add(fields);
        }

        return rows;
    }
}
