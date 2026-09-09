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

        var rows = SpreadsheetFile.Read(await File.ReadAllTextAsync(arguments.Spreadsheet!, cancellation.Token));
        Console.WriteLine($"Matching {rows.Count} rows against the catalogue. This is paced at one request "
            + "per second, so it takes about as many seconds as there are rows.");

        var report = await new MatchPass(catalog, Console.Out).RunAsync(rows, cancellation.Token);

        await File.WriteAllTextAsync(arguments.Matched, SpreadsheetFile.Write(report.Matched), cancellation.Token);
        await File.WriteAllTextAsync(arguments.Unmatched, SpreadsheetFile.Write(report.Unmatched), cancellation.Token);

        Console.WriteLine();
        Console.WriteLine($"{report.Matched.Count} matched → {arguments.Matched}");
        Console.WriteLine($"{report.Unmatched.Count} unmatched → {arguments.Unmatched}");
        Console.WriteLine("Fill in the 'musicbrainz id' column of the unmatched file for the rows worth "
            + "rescuing, then run the import.");
        return 0;
    }

    case "import":
    {
        var rows = new List<SpreadsheetRow>();

        foreach (var path in new[] { arguments.Matched, arguments.Unmatched })
        {
            if (File.Exists(path))
            {
                rows.AddRange(SpreadsheetFile.Read(await File.ReadAllTextAsync(path, cancellation.Token)));
            }
        }

        using var api = ApiClient(arguments);

        Console.WriteLine($"Importing {rows.Count} rows into {arguments.Api}.");

        var report = await new ImportPass(api, catalog, Console.Out).RunAsync(rows, cancellation.Token);

        Console.WriteLine();
        Console.WriteLine(report);
        return report.Failed == 0 ? 0 : 1;
    }

    default:
        Console.Error.WriteLine(Arguments.Usage);
        return 1;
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
          match  --spreadsheet <export.csv> [--matched matched.csv] [--unmatched unmatched.csv]
                 Asks the catalogue about every row and writes the two files.
                 Reads nothing but the spreadsheet; writes nothing to the app.
                 Refuses to overwrite either file, so a second run cannot throw
                 away identifiers you typed in by hand.

          import --api <url> [--matched matched.csv] [--unmatched unmatched.csv]
                 [--credentials user:password]
                 Posts every row that has an identifier. Safe to run again.
        """;

    public required string Command { get; init; }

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

        var parsed = new Arguments
        {
            Command = args[0],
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
