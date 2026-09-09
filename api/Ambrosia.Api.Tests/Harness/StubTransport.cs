using System.Net;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// The far end of an HTTP call, scripted. Retrying and pacing are the only
/// behaviour in this codebase that cannot be observed through the application's
/// own HTTP seam — they are about requests the application makes, not ones it
/// answers — so they are tested here, against a transport that never leaves the
/// process. ADR-0009.
/// </summary>
public sealed class StubTransport(params Func<HttpResponseMessage>[] script) : HttpMessageHandler
{
    /// <summary>Every request that reached the wire, in order.</summary>
    public List<HttpRequestMessage> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Requests.Add(request);

        // The last scripted answer stands for every later call, so "keeps
        // failing" is one entry rather than a guess at how many tries happen.
        var step = script[Math.Min(Requests.Count - 1, script.Length - 1)];

        return Task.FromResult(step());
    }

    public static Func<HttpResponseMessage> Answering(HttpStatusCode status, string? json = null) =>
        () => new HttpResponseMessage(status)
        {
            Content = new StringContent(json ?? string.Empty, System.Text.Encoding.UTF8, "application/json"),
        };
}
