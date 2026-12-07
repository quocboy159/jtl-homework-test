// Bus registration for both services: service-specific queue names, short retry that skips
// errors a retry can't fix, per-endpoint concurrency. MassTransit.RabbitMQ [8.5.12,9.0.0).
using FluentValidation;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using ShipmentService.Features.Events;
using StockService.Features;

namespace Messaging.Registration;

public static class MessagingRegistration
{
    public static IServiceCollection AddStockMessaging(this IServiceCollection services, string rabbitMqConnectionString)
    {
        services.AddMassTransit(bus =>
        {
            bus.SetKebabCaseEndpointNameFormatter();

            // Queue "shipment-created-stock-service". Without InstanceId, every service with a
            // ShipmentCreatedConsumer shares the queue "shipment-created" and each event reaches one of them.
            bus.AddConsumer<ShipmentCreatedConsumer>()
                .Endpoint(e =>
                {
                    e.InstanceId = "stock-service";
                    e.ConcurrentMessageLimit = 8;
                });

            bus.AddConfigureEndpointsCallback((_, _, endpoint) => endpoint.UseMessageRetry(ConfigureRetry));

            bus.UsingRabbitMq((context, cfg) =>
            {
                cfg.Host(new Uri(rabbitMqConnectionString));
                cfg.ConfigureEndpoints(context);
            });
        });

        return services;
    }

    public static IServiceCollection AddShipmentMessaging(this IServiceCollection services, string rabbitMqConnectionString)
    {
        services.AddMassTransit(bus =>
        {
            bus.SetKebabCaseEndpointNameFormatter();

            // Queue "stock-reservation-failed-shipment-service".
            bus.AddConsumer<StockReservationFailedConsumer>()
                .Endpoint(e => e.InstanceId = "shipment-service");

            bus.AddConfigureEndpointsCallback((_, _, endpoint) => endpoint.UseMessageRetry(ConfigureRetry));

            bus.UsingRabbitMq((context, cfg) =>
            {
                cfg.Host(new Uri(rabbitMqConnectionString));
                cfg.ConfigureEndpoints(context);
            });
        });

        return services;
    }

    // Short and bounded: a retry holds the message and a concurrency slot while it waits.
    // Longer outages go to _error and get re-driven; business failures never throw.
    public static void ConfigureRetry(IRetryConfigurator retry)
    {
        retry.Intervals(TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        retry.Ignore<ValidationException>();
        retry.Ignore<ArgumentException>();
    }
}
