using Ambrosia.Api.Abstractions;
using FluentValidation;

namespace Ambrosia.Api.Dispatch;

/// <summary>
/// Shape validation, applied to every request that has a validator, so it can
/// never be forgotten in a slice. Only shape: an invariant belongs to the
/// entity and a rule that needs the database belongs to the handler, because
/// only a handler can return the data a recovery path needs. ADR-0008.
/// </summary>
public sealed class ValidationBehaviour(IServiceProvider services) : IPipelineBehaviour
{
    public async Task<Result<TResponse>> HandleAsync<TResponse>(
        IRequest<TResponse> request,
        Func<Task<Result<TResponse>>> next,
        CancellationToken cancellationToken)
    {
        var validatorType = typeof(IValidator<>).MakeGenericType(request.GetType());

        // A use case without shape rules has no validator, and that is not a
        // mistake worth failing over.
        if (services.GetService(validatorType) is not IValidator validator)
        {
            return await next();
        }

        var context = new ValidationContext<object>(request);
        var result = await validator.ValidateAsync(context, cancellationToken);

        if (result.IsValid)
        {
            return await next();
        }

        var errorsByField = result.Errors
            .GroupBy(failure => CamelCase(failure.PropertyName))
            .ToDictionary(
                group => group.Key,
                group => group.Select(failure => failure.ErrorMessage).ToArray());

        return Result<TResponse>.Failure(Error.Validation(
            "request.invalid",
            string.Join(" ", result.Errors.Select(failure => failure.ErrorMessage)),
            errorsByField));
    }

    /// <summary>
    /// The wire spells fields the way the JSON does, so a message the web app
    /// shows is keyed by the field the reviewer actually typed into.
    /// </summary>
    private static string CamelCase(string propertyName) =>
        string.IsNullOrEmpty(propertyName)
            ? propertyName
            : char.ToLowerInvariant(propertyName[0]) + propertyName[1..];
}
