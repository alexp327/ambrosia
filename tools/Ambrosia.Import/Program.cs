using System.Net.Http.Headers;
using System.Text;
using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Catalog;
using Ambrosia.Api.Configuration;
using Ambrosia.Import;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// A one-off tool, run by a person at a terminal, so it argues with them here
// rather than failing halfway through four hundred rows. See README.md for what
// the two passes are and why there are two.
var arguments = Arguments.Parse(args);

if (arguments is null)
{
    Console.Error.WriteLine(Arguments.Usage);
    return 1;
}

var services = new ServiceCollection()
    .AddLogging(logging => logging.AddSimpleConsole().SetMinimumLevel(LogLevel.Warning))
    // The application's own catalogue, with its retries, its pacing and its
    // contact-bearing user agent: this tool makes hundreds of requests against a
    // free service, which is exactly when being a good citizen matters.
    .AddCatalog(new CatalogOptions())
    .BuildServiceProvider();

var catalog = services.GetRequiredService<IProjectCatalog>();

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, cancel) =>
{
    // Stopping is safe at any point: the import is idempotent, so a run that was
    // interrupted is resumed by running it again.
    cancel.Cancel = true;
    cancellation.Cancel();
};

switch (arguments.Command)
{
    case "match":
    {
        // The unmatched file is where the developer types identifiers in by
        // hand. Overwriting it would throw that work away silently, so a second
        // run says so and stops rather than being clever about merging.
        if (Existing(arguments) is { } existing)
        {
            Console.Error.WriteLine(
                $"{existing} already exists, and matching would overwrite it — along with any "
                + "identifier you have typed into it. Move it aside, or pass --matched and "
                + "--unmatched to write somewhere else.");
            return 1;
        }

        var spreadsheet = await File.ReadAllTextAsync(arguments.Spreadsheet!, cancellation.Token);
        var pass = new MatchPass(catalog, Console.Out, TimeProvider.System);

        // The two kinds share the pass and the rule; only the row and its file differ.
        var (matched, unmatched) = arguments.Kind switch
        {
            Kind.Backlog => await Match(pass, BacklogFile.Read(spreadsheet), BacklogFile.Write, arguments, cancellation.Token),
            _ => await Match(pass, SpreadsheetFile.Read(spreadsheet), SpreadsheetFile.Write, arguments, cancellation.Token),
        };

        Console.WriteLine();
        Console.WriteLine($"{matched} matched → {arguments.Matched}");
        Console.WriteLine($"{unmatched} unmatched → {arguments.Unmatched}");
        Console.WriteLine("Fill in the 'musicbrainz id' column of the unmatched file for the rows worth "
            + "rescuing, then run the import.");
        return 0;
    }

    case "import":
    {
        using var api = ApiClient(arguments);
        var pass = new ImportPass(api, catalog, Console.Out, TimeProvider.System);

        var report = arguments.Kind switch
        {
            Kind.Backlog => await pass.RunAsync(await Read(BacklogFile.Read, arguments, cancellation.Token), cancellation.Token),
            _ => await pass.RunAsync(await Read(SpreadsheetFile.Read, arguments, cancellation.Token), cancellation.Token),
        };

        Console.WriteLine();
        Console.WriteLine(report);
        return report.Failed == 0 ? 0 : 1;
    }

    default:
        Console.Error.WriteLine(Arguments.Usage);
        return 1;
}

static async Task<(int Matched, int Unmatched)> Match<TRow>(
    MatchPass pass,
    IReadOnlyList<TRow> rows,
    Func<IEnumerable<TRow>, string> write,
    Arguments arguments,
    CancellationToken cancellationToken)
    where TRow : IMatchableRow<TRow>
{
    Console.WriteLine($"Matching {rows.Count} {arguments.KindName} rows against the catalogue. This is paced at "
        + "one request per second, so it takes about as many seconds as there are rows.");

    var report = await pass.RunAsync(rows, cancellationToken);

    await File.WriteAllTextAsync(arguments.Matched, write(report.Matched), cancellationToken);
    await File.WriteAllTextAsync(arguments.Unmatched, write(report.Unmatched), cancellationToken);

    return (report.Matched.Count, report.Unmatched.Count);
}

static async Task<IReadOnlyList<TRow>> Read<TRow>(
    Func<string, IReadOnlyList<TRow>> read,
    Arguments arguments,
    CancellationToken cancellationToken)
{
    var rows = new List<TRow>();

    foreach (var path in new[] { arguments.Matched, arguments.Unmatched })
    {
        if (File.Exists(path))
        {
            rows.AddRange(read(await File.ReadAllTextAsync(path, cancellationToken)));
        }
    }

    Console.WriteLine($"Importing {rows.Count} {arguments.KindName} rows into {arguments.Api}.");
    return rows;
}

static string? Existing(Arguments arguments) =>
    new[] { arguments.Matched, arguments.Unmatched }.FirstOrDefault(File.Exists);

static HttpClient ApiClient(Arguments arguments)
{
    var client = new HttpClient
    {
        BaseAddress = new Uri(arguments.Api!),
        // Generous: creating a Review fetches cover art, and that is somebody
        // else's service on the other end of it.
        Timeout = TimeSpan.FromSeconds(60),
    };

    // The deployed stack is behind basic auth at Caddy, which is the entire
    // access control mechanism (ADR-0003), so a real import has to carry it.
    if (arguments.Credentials is { } credentials)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials)));
    }

    return client;
}

/// <summary>
/// The command line, parsed once and validated before anything runs: a tool
/// somebody points at four hundred rows should complain about a missing argument
/// immediately, not after the first fifty.
/// </summary>
internal sealed record Arguments
{
    public const string Usage =
        """
        Usage:
          match  --spreadsheet <export.csv> [--kind reviews|backlog]
                 [--matched matched.csv] [--unmatched unmatched.csv]
                 Asks the catalogue about every row and writes the two files.
                 Reads nothing but the spreadsheet; writes nothing to the app.
                 Refuses to overwrite either file, so a second run cannot throw
                 away identifiers you typed in by hand.

          import --api <url> [--kind reviews|backlog]
                 [--matched matched.csv] [--unmatched unmatched.csv]
                 [--credentials user:password]
                 Posts every row that has an identifier. Safe to run again.

          --kind reviews (the default) reads the reviews sheet and posts Reviews;
          --kind backlog reads the "Need to Listen to" sheet and posts Backlog
          Entries. Give both passes the same kind.
        """;

    public required string Command { get; init; }

    /// <summary>Reviews by default, as before backlog mode existed.</summary>
    public Kind Kind { get; init; } = Kind.Reviews;

    /// <summary>The kind as it is typed on the command line, and said back.</summary>
    public string KindName => Names.Single(name => name.Value == Kind).Key;

    /// <summary>The one place a typed kind and a <see cref="Import.Kind"/> are matched up.</summary>
    private static readonly Dictionary<string, Kind> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["reviews"] = Kind.Reviews,
        ["backlog"] = Kind.Backlog,
    };

    public string? Spreadsheet { get; init; }

    public string Matched { get; init; } = "matched.csv";

    public string Unmatched { get; init; } = "unmatched.csv";

    public string? Api { get; init; }

    public string? Credentials { get; init; }

    public static Arguments? Parse(string[] args)
    {
        if (args.Length == 0)
        {
            return null;
        }

        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (var index = 1; index + 1 < args.Length; index += 2)
        {
            values[args[index].TrimStart('-')] = args[index + 1];
        }

        if (!Names.TryGetValue(Value(values, "kind") ?? "reviews", out var kind))
        {
            return null;
        }

        var parsed = new Arguments
        {
            Command = args[0],
            Kind = kind,
            Spreadsheet = Value(values, "spreadsheet"),
            Matched = Value(values, "matched") ?? "matched.csv",
            Unmatched = Value(values, "unmatched") ?? "unmatched.csv",
            Api = Value(values, "api"),
            Credentials = Value(values, "credentials"),
        };

        return parsed.Command switch
        {
            "match" when parsed.Spreadsheet is not null => parsed,
            "import" when parsed.Api is not null => parsed,
            _ => null,
        };
    }

    private static string? Value(Dictionary<string, string> values, string name) =>
        values.TryGetValue(name, out var value) ? value : null;
}

/// <summary>Which sheet is read, and what each row becomes.</summary>
internal enum Kind
{
    /// <summary>The reviews sheet; each row a Review.</summary>
    Reviews,

    /// <summary>The "Need to Listen to" sheet; each row a Backlog Entry.</summary>
    Backlog,
}
