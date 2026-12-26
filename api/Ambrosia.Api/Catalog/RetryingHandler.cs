using System.Net;

namespace Ambrosia.Api.Catalog;

/// <summary>
/// Retries the failures that go away on their own. ADR-0002 measured between a
/// quarter and a half of MusicBrainz searches answering 503, so a single attempt
/// would make search look broken most sessions.
///
/// The wait doubles from <c>initialBackoff</c>. A client whose attempts
/// <see cref="PacingHandler"/> already spaces can pass zero, for a steady gap.
///
/// Only server-side and transport failures are retried. A 404 is an answer and
/// a 400 is our mistake; repeating either wastes a request the rate limiter has
/// to pay for.
/// </summary>
public sealed class RetryingHandler(
    int maximumAttempts,
    TimeSpan initialBackoff,
    Func<TimeSpan, CancellationToken, Task>? delay = null) : DelegatingHandler
{
    private readonly Func<TimeSpan, CancellationToken, Task> _delay =
        delay ?? ((duration, cancellationToken) => Task.Delay(duration, cancellationToken));

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var backoff = initialBackoff;

        for (var attempt = 1; ; attempt++)
        {
            var last = attempt >= maximumAttempts;

            try
            {
                var response = await base.SendAsync(request, cancellationToken);

                if (last || !WorthRetrying(response.StatusCode))
                {
                    return response;
                }

                response.Dispose();
            }
            catch (HttpRequestException) when (!last)
            {
                // A refused connection is the same transient failure as a 503,
                // and is what a service being restarted looks like.
            }

            await _delay(backoff, cancellationToken);
            backoff *= 2;
        }
    }

    private static bool WorthRetrying(HttpStatusCode status) =>
        status is HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout
            || (int)status >= 500;
}
