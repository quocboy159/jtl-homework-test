using StockService.PublicApi;
using Wolverine;
using Wolverine.RabbitMQ;

namespace StockService.Features.Messaging;

// Wolverine publishing an event that services still on MassTransit consume.
// MassTransit consumers bind their queues to a fanout exchange named "<Namespace>:<TypeName>",
// so publish to exactly that exchange and wrap the message in MassTransit's envelope.
public static class StockEventsToMassTransit
{
    public const string StockDecreasedExchange = "StockService.PublicApi:StockDecreasedEvent";

    public static WolverineOptions PublishStockEventsToMassTransit(this WolverineOptions opts)
    {
        opts.PublishMessage<StockDecreasedEvent>()
            .ToRabbitExchange(StockDecreasedExchange)
            .UseMassTransitInterop();

        return opts;
    }
}

// In the handler, publish as usual. Inject IMessageBus, or return the event as a cascading message:
//
//   public async Task HandleAsync(ShipmentCreatedEvent message, IMessageBus bus, CancellationToken ct)
//   {
//       ...
//       await bus.PublishAsync(new StockDecreasedEvent(message.OrderId, totalQuantity));
//   }
//
// Without the PublishMessage<T>() route above, PublishAsync finds no subscriber, logs
// "No routes can be determined" at Information level and drops the message without an error.
