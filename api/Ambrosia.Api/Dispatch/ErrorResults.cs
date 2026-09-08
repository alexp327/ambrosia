using Ambrosia.Api.Abstractions;

namespace Ambrosia.Api.Dispatch;

/// <summary>
/// The one place a failure becomes HTTP. Errors are uniform ProblemDetails, so
/// this is a decision made once rather than per endpoint, and the generated
/// TypeScript needs the error shape written by hand exactly once. ADR-0008.
/// </summary>
public static class ErrorResults
{
    /// <summary>
    /// Turns a dispatched result into a response: <paramref name="onSuccess"/>
    /// decides what success looks like, and failure is never the endpoint's
    /// decision.
    /// </summary>
    public static IResult ToHttp<T>(this Result<T> result, Func<T, IResult> onSuccess) =>
        result.IsSuccess ? onSuccess(result.Value) : result.Error.ToProblem();

    public static IResult ToProblem(this Error error) => error.Type switch
    {
        // Nothing to say: a 404 body would only repeat the URL.
        ErrorType.NotFound => Results.NotFound(),
        _ => Results.Problem(
            detail: error.Message,
            statusCode: StatusFor(error.Type),
            // The payload is what makes an Error worth more than an exception:
            // the duplicate-review conflict names the Review to go to instead.
            extensions: error.Payload is null ? null : new Dictionary<string, object?>(error.Payload)),
    };

    private static int StatusFor(ErrorType type) => type switch
    {
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError,
    };
}
