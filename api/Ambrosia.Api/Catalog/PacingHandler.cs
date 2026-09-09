namespace Ambrosia.Api.Catalog;

/// <summary>
/// Keeps outbound requests to one every <see cref="_interval"/>, across every
/// caller. A free service that asks for one request per second blocks the
/// addresses that ignore it, so this is not a throttle we can afford to treat
/// as advisory. ADR-0002.
///
/// A handler rather than something a catalogue calls: pacing is a property of
/// the connection to a service, and putting it here means no implementation can
/// forget it.
/// </summary>
public sealed class PacingHandler(
    TimeSpan interval,
    Func<TimeSpan, CancellationToken, Task>? delay = null) : DelegatingHandler
{
    private readonly TimeSpan _interval = interval;

    private readonly Func<TimeSpan, CancellationToken, Task> _delay =
        delay ?? ((duration, cancellationToken) => Task.Delay(duration, cancellationToken));

    /// <summary>One request at a time, so the gap below is the gap that happens.</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);

    private long _lastSentAt = long.MinValue;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);

        try
        {
            if (_lastSentAt != long.MinValue)
            {
                var since = TimeProvider.System.GetElapsedTime(_lastSentAt);
                if (since < _interval)
                {
                    await _delay(_interval - since, cancellationToken);
                }
            }

            return await base.SendAsync(request, cancellationToken);
        }
        finally
        {
            // Measured from the end of the previous request rather than its
            // start: a slow response has already spent the interval.
            _lastSentAt = TimeProvider.System.GetTimestamp();
            _gate.Release();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _gate.Dispose();
        }

        base.Dispose(disposing);
    }
}
