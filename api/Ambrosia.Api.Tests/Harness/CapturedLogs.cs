using System.Collections.Concurrent;
using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// The test host's log exporter, in place of OTLP: every log record the app
/// would send, copied as it is exported. The SDK pools and reuses
/// <see cref="LogRecord"/>s, so nothing of the original is kept.
///
/// Like spans, logs from other hosts in the process can arrive here; a test
/// looks only at records in its own trace.
/// </summary>
public sealed class CapturedLogs : BaseExporter<LogRecord>
{
    private readonly ConcurrentQueue<ExportedLog> _logs = new();

    public override ExportResult Export(in Batch<LogRecord> batch)
    {
        foreach (var record in batch)
        {
            _logs.Enqueue(new ExportedLog(
                record.TraceId,
                record.CategoryName ?? string.Empty,
                [
                    record.Body ?? string.Empty,
                    record.FormattedMessage ?? string.Empty,
                    record.Exception?.ToString() ?? string.Empty,
                    .. (record.Attributes ?? []).Select(pair => $"{pair.Key}={pair.Value}"),
                ]));
        }

        return ExportResult.Success;
    }

    public IReadOnlyList<ExportedLog> InTrace(ActivityTraceId traceId) =>
        [.. _logs.Where(log => log.TraceId == traceId)];
}

/// <summary>
/// One exported record: its trace, its category, and every string it carried
/// — body, formatted message, exception and attributes — for leak checks.
/// </summary>
public sealed record ExportedLog(ActivityTraceId TraceId, string Category, IReadOnlyList<string> Values);
