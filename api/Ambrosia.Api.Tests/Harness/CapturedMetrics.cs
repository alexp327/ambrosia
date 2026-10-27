using System.Collections.Concurrent;
using OpenTelemetry;
using OpenTelemetry.Metrics;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// The test host's metric exporter, in place of OTLP. Nothing is exported on a
/// timer: a test calls <see cref="Collect"/> once its requests are done and
/// reads every series the app would have sent.
///
/// The SDK reuses its <see cref="Metric"/> objects between collections, so each
/// point is copied out as it is exported.
/// </summary>
public sealed class CapturedMetrics : BaseExporter<Metric>
{
    private readonly ConcurrentQueue<ExportedSeries> _series = new();

    public CapturedMetrics() => Reader = new BaseExportingMetricReader(this);

    /// <summary>What the test host registers in place of OTLP's periodic reader.</summary>
    public MetricReader Reader { get; }

    public IReadOnlyList<ExportedSeries> Collect()
    {
        Reader.Collect();
        return [.. _series];
    }

    public override ExportResult Export(in Batch<Metric> batch)
    {
        foreach (var metric in batch)
        {
            foreach (ref readonly var point in metric.GetMetricPoints())
            {
                var tags = new Dictionary<string, string>();
                foreach (var tag in point.Tags)
                {
                    tags[tag.Key] = tag.Value?.ToString() ?? string.Empty;
                }

                _series.Enqueue(new ExportedSeries(metric.Name, tags));
            }
        }

        return ExportResult.Success;
    }
}

/// <summary>One series: a metric's name and the labels that make it distinct.</summary>
public sealed record ExportedSeries(string Name, IReadOnlyDictionary<string, string> Labels);
