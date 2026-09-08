using System.Diagnostics;
using Ambrosia.Api.Abstractions;

namespace Ambrosia.Api.Dispatch;

/// <summary>
/// What the app did, without a logging call in every handler: the use case's
/// name, how long it took, and whether it succeeded or which error it returned.
/// </summary>
public sealed class LoggingBehaviour(ILogger<LoggingBehaviour> logger) : IPipelineBehaviour
{
    public async Task<Result<TResponse>> HandleAsync<TResponse>(
        IRequest<TResponse> request,
        Func<Task<Result<TResponse>>> next,
        CancellationToken cancellationToken)
    {
        var name = request.GetType().Name;
        var stopwatch = Stopwatch.StartNew();

        var result = await next();

        stopwatch.Stop();

        if (result.IsSuccess)
        {
            logger.LogInformation(
                "{Request} succeeded in {ElapsedMilliseconds}ms.", name, stopwatch.ElapsedMilliseconds);
        }
        else
        {
            // Expected failure, so this is information rather than a warning:
            // reviewing something twice is the app working.
            logger.LogInformation(
                "{Request} failed in {ElapsedMilliseconds}ms with {ErrorCode}.",
                name,
                stopwatch.ElapsedMilliseconds,
                result.Error.Code);
        }

        return result;
    }
}
