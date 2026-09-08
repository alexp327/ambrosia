using System.Diagnostics.CodeAnalysis;

namespace Ambrosia.Api.Abstractions;

/// <summary>
/// The outcome of a use case: a value, or an <see cref="Error"/> describing why
/// there is not one. Handlers return this rather than throwing or returning
/// <c>IResult</c>, so a handler can be exercised without a web host and without
/// catching exceptions for control flow. ADR-0008.
/// </summary>
public readonly record struct Result<T>
{
    private readonly T? _value;

    private Result(T value)
    {
        _value = value;
        Error = null;
    }

    private Result(Error error)
    {
        _value = default;
        Error = error;
    }

    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    public Error? Error { get; }

    /// <summary>
    /// Only meaningful when <see cref="IsSuccess"/>. Reading it on a failure is
    /// a programming error, not an expected outcome, so it throws.
    /// </summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"A failed result has no value: {Error!.Code}.");

    public static Result<T> Success(T value) => new(value);

    public static Result<T> Failure(Error error) => new(error);

    /// <summary>Lets a handler `return SomeError;` without naming the wrapper.</summary>
    public static implicit operator Result<T>(Error error) => new(error);

    public static implicit operator Result<T>(T value) => new(value);
}
