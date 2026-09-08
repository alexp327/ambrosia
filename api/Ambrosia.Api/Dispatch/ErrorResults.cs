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
        ErrorType.Validation => Problem(error, StatusCodes.Status400BadRequest),
        ErrorType.Conflict => Problem(error, StatusCodes.Status409Conflict),
        // Not our fault and not permanent: the status says "ask again later",
        // which is exactly what the search screen tells the reviewer.
        ErrorType.Unavailable => Problem(error, StatusCodes.Status503ServiceUnavailable),
        _ => Problem(error, StatusCodes.Status500InternalServerError),
    };

    private static IResult Problem(Error error, int statusCode) => Results.Problem(
        detail: error.Message,
        statusCode: statusCode,
        // The payload is what makes an Error worth more than an exception: the
        // duplicate-review conflict names the Review to go to instead.
        extensions: error.Payload is null ? null : new Dictionary<string, object?>(error.Payload));
}
