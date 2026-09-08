namespace Ambrosia.Api.Abstractions;

/// <summary>
/// What kind of failure this is. The only thing that decides a status code, so
/// mapping a failure to HTTP is one function rather than a decision per
/// endpoint. ADR-0008.
/// </summary>
public enum ErrorType
{
    NotFound,
    Validation,
    Conflict,
    Unexpected,
}

/// <summary>
/// An expected failure. The payload is what makes this worth having over an
/// exception hierarchy: the duplicate-review conflict carries the existing
/// Review's id, so the reviewer is taken to their Review rather than a dead end.
/// Its members are merged into the ProblemDetails document as extensions.
/// </summary>
public sealed record Error(
    ErrorType Type,
    string Code,
    string Message,
    IReadOnlyDictionary<string, object?>? Payload = null)
{
    public static Error NotFound(string code, string message) =>
        new(ErrorType.NotFound, code, message);

    /// <summary>
    /// A validation failure names the field it is about. The payload is the
    /// <c>errors</c> member of an RFC 7807 validation problem, which is the
    /// shape the web app already reads a message out of.
    /// </summary>
    public static Error Validation(string code, string message, string field) =>
        new(
            ErrorType.Validation,
            code,
            message,
            new Dictionary<string, object?>
            {
                ["errors"] = new Dictionary<string, string[]> { [field] = [message] },
            });

    public static Error Validation(
        string code,
        string message,
        IReadOnlyDictionary<string, string[]> errorsByField) =>
        new(
            ErrorType.Validation,
            code,
            message,
            new Dictionary<string, object?> { ["errors"] = errorsByField });

    public static Error Conflict(
        string code,
        string message,
        IReadOnlyDictionary<string, object?>? payload = null) =>
        new(ErrorType.Conflict, code, message, payload);
}
