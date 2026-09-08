using System.Collections.Concurrent;
using System.Reflection;
using Ambrosia.Api.Abstractions;

namespace Ambrosia.Api.Dispatch;

/// <summary>
/// Finds the one handler registered for a request and runs it inside the
/// pipeline. Hand-rolled rather than MediatR: the whole of the machinery worth
/// having is on this screen. ADR-0006.
/// </summary>
public sealed class Dispatcher(IServiceProvider services) : IDispatcher
{
    /// <summary>
    /// The request's concrete type is only known at run time, so the handler's
    /// <c>HandleAsync</c> is reached by reflection. Resolving the method is the
    /// expensive half, so it is resolved once per request type.
    /// </summary>
    private static readonly ConcurrentDictionary<(Type Request, Type Response), MethodInfo> HandleMethods = new();

    public Task<Result<TResponse>> SendAsync<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken)
    {
        Func<Task<Result<TResponse>>> pipeline = () => InvokeHandlerAsync(request, cancellationToken);

        // Reversed so the first registered behaviour is the outermost one, which
        // is the order the registrations read in.
        foreach (var behaviour in services.GetServices<IPipelineBehaviour>().Reverse())
        {
            var next = pipeline;
            pipeline = () => behaviour.HandleAsync(request, next, cancellationToken);
        }

        return pipeline();
    }

    private Task<Result<TResponse>> InvokeHandlerAsync<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken)
    {
        var requestType = request.GetType();
        var handlerType = typeof(IHandler<,>).MakeGenericType(requestType, typeof(TResponse));

        // A missing handler is a wiring mistake, not an expected failure, so it
        // throws rather than becoming a Result. Assembly scanning hides nothing:
        // this fails loudly the first time the use case is dispatched.
        var handler = services.GetService(handlerType)
            ?? throw new InvalidOperationException(
                $"No handler is registered for {requestType.Name}.");

        var handle = HandleMethods.GetOrAdd(
            (requestType, typeof(TResponse)),
            _ => handlerType.GetMethod(nameof(IHandler<IRequest<TResponse>, TResponse>.HandleAsync))!);

        return (Task<Result<TResponse>>)handle.Invoke(handler, [request, cancellationToken])!;
    }
}
