namespace Ambrosia.Api.Abstractions;

/// <summary>
/// Something the dispatcher can send. Never implemented directly: a use case is
/// a command or a query, and this exists so both travel the same pipeline.
/// </summary>
public interface IRequest<TResponse>;

/// <summary>A use case that writes. ADR-0007: it runs in one transaction.</summary>
public interface ICommand<TResponse> : IRequest<TResponse>;

/// <summary>A use case that reads.</summary>
public interface IQuery<TResponse> : IRequest<TResponse>;

/// <summary>
/// The whole of a use case's behaviour. Found by assembly scan, so adding one
/// is a file rather than a file and a registration.
/// </summary>
public interface IHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Wraps every dispatch. Validation, logging and the command's transaction,
/// and nothing else — mapping a throw to a response belongs to ASP.NET's
/// exception handler. ADR-0006, ADR-0007.
/// </summary>
public interface IPipelineBehaviour
{
    Task<Result<TResponse>> HandleAsync<TResponse>(
        IRequest<TResponse> request,
        Func<Task<Result<TResponse>>> next,
        CancellationToken cancellationToken);
}

/// <summary>The single entry point every use case is invoked through.</summary>
public interface IDispatcher
{
    Task<Result<TResponse>> SendAsync<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken);
}

/// <summary>
/// The response of a command with nothing to say — deleting a Review. A
/// dedicated type rather than <c>bool</c>, which would invite reading meaning
/// into the value.
/// </summary>
public sealed record Nothing
{
    public static readonly Nothing Value = new();
}
