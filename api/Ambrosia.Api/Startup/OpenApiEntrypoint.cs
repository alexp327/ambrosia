using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Ambrosia.Api.Startup;

/// <summary>
/// Writes the OpenAPI document to a file and exits, the same way the migrator
/// shares this image with a different entrypoint. The document is generated
/// from the routes that were actually mapped, so it cannot describe an API the
/// app does not serve.
/// </summary>
public static class OpenApiEntrypoint
{
    public const string WriteFlag = "--write-openapi";

    /// <summary>The document <c>AddOpenApi()</c> registers when it is not named.</summary>
    private const string DocumentName = "v1";

    public static bool IsRequested(string[] args) => args.Contains(WriteFlag);

    /// <summary>The path is the argument after the flag.</summary>
    public static string PathFrom(string[] args) =>
        args.SkipWhile(arg => arg != WriteFlag).Skip(1).FirstOrDefault()
        ?? throw new InvalidOperationException(
            $"{WriteFlag} needs the path to write the document to.");

    /// <summary>
    /// Routes are only visible to the document generator once the app has
    /// started, so it does start — on a port the operating system picks, so a
    /// build never collides with anything already listening.
    /// </summary>
    public static void Configure(WebApplicationBuilder builder) =>
        builder.WebHost.UseUrls("http://127.0.0.1:0");

    public static async Task<int> RunAsync(
        WebApplication app,
        string path,
        CancellationToken cancellationToken = default)
    {
        await app.StartAsync(cancellationToken);

        // Registered per document name, and there is exactly one document.
        var provider = app.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>(DocumentName);
        var document = await provider.GetOpenApiDocumentAsync(cancellationToken);

        await using (var stream = File.Create(path))
        {
            await document.SerializeAsync(
                stream,
                OpenApiSpecVersion.OpenApi3_1,
                OpenApiConstants.Json,
                settings: null,
                cancellationToken);
        }

        await app.StopAsync(cancellationToken);

        return 0;
    }
}
