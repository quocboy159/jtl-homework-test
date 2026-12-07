using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Modules.Shipments.Features.Decorators;

// Only for repos that want MediatR-style cross-cutting behavior on every handler.
// Decorators need a shared generic interface; concrete handler classes cannot be decorated.
public interface IHandler<in TRequest, TResponse>
{
    Task<TResponse> HandleAsync(TRequest request, CancellationToken cancellationToken);
}

public sealed record GetShipmentStatusQuery(string ShipmentNumber);

internal sealed class GetShipmentStatusHandler : IHandler<GetShipmentStatusQuery, string>
{
    public Task<string> HandleAsync(GetShipmentStatusQuery request, CancellationToken cancellationToken)
        => Task.FromResult($"Shipment {request.ShipmentNumber}: Created");
}

internal sealed class LoggingHandlerDecorator<TRequest, TResponse>(
    IHandler<TRequest, TResponse> inner,
    ILogger<LoggingHandlerDecorator<TRequest, TResponse>> logger)
    : IHandler<TRequest, TResponse>
{
    public async Task<TResponse> HandleAsync(TRequest request, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var response = await inner.HandleAsync(request, cancellationToken);
        logger.LogInformation("Handled {RequestName} in {ElapsedMs} ms",
            typeof(TRequest).Name, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        return response;
    }
}

public static class HandlerDecoratorRegistration
{
    public static IServiceCollection AddShipmentHandlersWithDecorators(this IServiceCollection services)
    {
        services.Scan(scan => scan
            .FromAssemblyOf<GetShipmentStatusQuery>()
            // Skip open generic types, or the decorator itself is registered as a handler.
            .AddClasses(classes => classes
                .AssignableTo(typeof(IHandler<,>))
                .Where(type => !type.IsGenericTypeDefinition), publicOnly: false)
            .AsImplementedInterfaces()
            .WithScopedLifetime());

        // Registered after the handlers. The last Decorate call is the outermost wrapper.
        services.Decorate(typeof(IHandler<,>), typeof(LoggingHandlerDecorator<,>));

        return services;
    }
}
