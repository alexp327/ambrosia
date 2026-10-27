using System.Collections.Concurrent;
using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Resources;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// The test host's exporter, in place of OTLP: every span the app finishes,
/// kept in memory alongside the resource it would have been sent with, so a
/// test asserts on what would leave the process.
///
/// Instrumentation listens process-wide, so a host also sees spans from any
/// other host running in parallel. A test therefore picks its own trace id and
/// sends it in a <c>traceparent</c> header (<see cref="Traced"/>), and only
/// looks at spans in that trace.
/// </summary>
public sealed class CapturedSpans : BaseExporter<Activity>
{
    private readonly ConcurrentQueue<Activity> _spans = new();

    /// <summary>What every span is exported with: service name, environment.</summary>
    public IReadOnlyDictionary<string, object> Resource =>
        ParentProvider?.GetResource().Attributes.ToDictionary(pair => pair.Key, pair => pair.Value)
        ?? new Dictionary<string, object>();

    public override ExportResult Export(in Batch<Activity> batch)
    {
        foreach (var span in batch)
        {
            _spans.Enqueue(span);
        }

        return ExportResult.Success;
    }

    public IReadOnlyList<Activity> InTrace(ActivityTraceId traceId) =>
        [.. _spans.Where(span => span.TraceId == traceId)];

    /// <summary>
    /// The server span ends after the response is written, so it can land a
    /// moment after the client has its answer. Waits for it, then returns the
    /// whole trace.
    /// </summary>
    public async Task<IReadOnlyList<Activity>> TraceOfRequestAsync(
        ActivityTraceId traceId,
        CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            if (InTrace(traceId).Any(span => span.Kind == ActivityKind.Server))
            {
                return InTrace(traceId);
            }

            await Task.Delay(20, cancellationToken);
        }

        throw new TimeoutException($"No server span was exported for trace {traceId}.");
    }
}

/// <summary>A request that starts a trace of the test's choosing.</summary>
public static class Traced
{
    public static (HttpRequestMessage Request, ActivityTraceId TraceId) Request(
        HttpMethod method,
        string url,
        HttpContent? content = null)
    {
        var traceId = ActivityTraceId.CreateRandom();
        var request = new HttpRequestMessage(method, url) { Content = content };
        // Sampled, as any caller's would be: the app keeps every trace.
        request.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");
        return (request, traceId);
    }
}
