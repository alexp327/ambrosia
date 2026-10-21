using Ambrosia.Api.Abstractions;
using FluentValidation;

namespace Ambrosia.Api.Dispatch;

/// <summary>
/// Wires dispatch up. Handlers and validators are found by scanning this
/// assembly, so adding a use case is a file rather than a file and a line in a
/// list. Endpoints are deliberately not scanned — see
/// <c>Features/*/…Endpoints.cs</c> and ADR-0006.
/// </summary>
public static class DispatchRegistration
{
    public static IServiceCollection AddDispatch(this IServiceCollection services)
    {
        services.AddScoped<IDispatcher, Dispatcher>();

        // Registration order is pipeline order, outermost first: a request is
        // logged whether or not validation lets it through, and a transaction
        // is only opened for a command that passed it.
        services.AddScoped<IPipelineBehaviour, LoggingBehaviour>();
        services.AddScoped<IPipelineBehaviour, ValidationBehaviour>();
        services.AddScoped<IPipelineBehaviour, TransactionBehaviour>();

        var assembly = typeof(DispatchRegistration).Assembly;

        foreach (var handler in assembly.GetTypes().Where(type => type is { IsAbstract: false, IsInterface: false }))
        {
            foreach (var contract in handler.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IHandler<,>)))
            {
                services.AddScoped(contract, handler);
            }
        }

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        return services;
    }
}
