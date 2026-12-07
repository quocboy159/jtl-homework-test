using Common.Application.Extensions;
using Common.Domain.Handlers;
using FluentValidation;
using JasperFx.Core;
using Microsoft.Extensions.Configuration;
using Npgsql;
using ShipmentService.PublicApi;
using StockService.Features.Events;
using StockService.Features.Features.DecreaseStock;
using StockService.Features.Tracing;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.RabbitMQ;

// ReSharper disable once CheckNamespace
namespace Microsoft.Extensions.DependencyInjection;

public static class StockServiceRegistration
{
    // MassTransit publishes every message type to a fanout exchange named "<Namespace>:<TypeName>".
    public const string ShipmentCreatedExchange = "ShipmentService.PublicApi:ShipmentCreatedEvent";

    // Our own queue. Never reuse the old MassTransit queue name: its arguments differ and the declare fails.
    public const string ShipmentCreatedQueue = "stock-service.shipment-created";
    public const string ShipmentCreatedErrorQueue = "stock-service.shipment-created.errors";

    public static string ActivityServiceName => StocksActivitySource.Instance.Name;

    public static IServiceCollection AddStockService(this IServiceCollection services, IConfiguration configuration)
    {
        return services
            .AddStockServiceApi()
            .AddStocksInfrastructure(configuration)
            .AddMessageQueue(configuration);
    }

    private static IServiceCollection AddStockServiceApi(this IServiceCollection services)
    {
        services.RegisterApiEndpointsFromAssemblyContaining(typeof(StockServiceRegistration));

        services.RegisterHandlersFromAssemblyContaining(typeof(StockServiceRegistration));

        services.AddValidatorsFromAssembly(typeof(StockServiceRegistration).Assembly);

        return services;
    }

    private static IServiceCollection AddMessageQueue(this IServiceCollection services, IConfiguration configuration)
    {
        var rabbitMqConnectionString = configuration.GetConnectionString("RabbitMq")!;

        services.AddWolverine(opts =>
        {
            // Wolverine scans only the application assembly by default; say which one holds the handlers
            opts.Discovery.IncludeAssembly(typeof(ShipmentCreatedHandler).Assembly);

            // Use-case handlers (public, "*Handler", HandleAsync(request, ct)) match Wolverine's conventions too
            opts.Discovery.CustomizeHandlerDiscovery(query => query.Excludes.Implements<IHandler>());

            // AddDbContext registers through a factory lambda, which generated code can't inline
            opts.CodeGeneration.AlwaysUseServiceLocationFor<IDecreaseStockHandler>();

            opts.UseRabbitMq(new Uri(rabbitMqConnectionString)).AutoProvision();

            opts.ListenToRabbitQueue(ShipmentCreatedQueue, queue => queue.BindExchange(ShipmentCreatedExchange))
                .DefaultIncomingMessage<ShipmentCreatedEvent>()
                .UseMassTransitInterop()
                .ProcessInline()
                .DeadLetterQueueing(new DeadLetterQueue(ShipmentCreatedErrorQueue));

            // Transient failures: retry in place, then dead-letter. Anything else is dead-lettered on the first failure.
            opts.Policies.OnException<NpgsqlException>(ex => ex.IsTransient)
                .OrInner<NpgsqlException>(ex => ex.IsTransient)
                .Or<TimeoutException>()
                .RetryWithCooldown(100.Milliseconds(), 1.Seconds(), 5.Seconds())
                .Then.MoveToErrorQueue();
        });

        return services;
    }
}
