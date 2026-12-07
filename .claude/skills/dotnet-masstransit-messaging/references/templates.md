# MassTransit in the templates

Only the **microservices** template uses MassTransit (checked on its .NET 10 version, Nov 12, 2026).
The vertical-slices and modular-monolith templates have no broker: in-process events there belong to
`dotnet-cross-module-communication`. If the repo was generated from the template and changed since,
trust the repo.

## Layout

| What | Where |
|---|---|
| Rules for agents | `AGENTS.md`: publish with `IPublishEndpoint` after `SaveChanges`, consumers idempotent by `OrderId`, "don't upgrade MassTransit past 8.x", never log the receiver's email or address |
| Package versions | `src/Directory.Packages.props`: `MassTransit` and `MassTransit.RabbitMQ` 8.5.2 (no net10.0 assets, works through net9.0). Testcontainers.RabbitMq 4.16.0 |
| Contracts | `src/Shipments/ShipmentService.PublicApi/ShipmentCreatedEvent.cs`; `src/Stocks/StockService.PublicApi/Contracts/` (HTTP contracts today, add events next to them or in the project root) |
| Project references | `StockService.Features` and `CarrierService.Features` reference `ShipmentService.PublicApi`; `ShipmentService.Features` already references `StockService.PublicApi` |
| Publisher | `src/Shipments/ShipmentService.Features/Features/CreateShipment/CreateShipment.Handler.cs`: `SaveChangesAsync`, then `publishEndpoint.Publish(new ShipmentCreatedEvent(...))` |
| Consumers | `src/Stocks/StockService.Features/Events/ShipmentCreatedConsumer.cs` (calls `IDecreaseStockHandler`), `src/Carriers/CarrierService.Features/Events/ShipmentCreatedConsumer.cs`. Shipments has no consumer yet |
| Bus registration | `src/<Service>/<X>Service.Features/DependencyInjection.cs`, private `AddMessageQueue` |
| Use-case handler | `src/Stocks/StockService.Features/Features/DecreaseStock/DecreaseStock.Handler.cs` |
| Marker table | `StockService.Domain/Entities/ProcessedOrder.cs` (`Id`, `OrderId`, `ProcessedAt`), unique index in `StockService.Infrastructure/Database/Mapping/ProcessedOrderConfiguration.cs` |
| Shipment state | `ShipmentService.Domain/Entities/Shipment.cs`: `Cancel()` returns `Result<Success>`, an error for `Delivered`, `Received` and `Cancelled` |
| Error codes | `StockService.Features/Features/Shared/Errors/StockErrors.cs`: `Stocks.ProductNotFound`, `Stocks.InsufficientStocks` |
| Tracing | `src/Common/Common.Infrastructure/DependencyInjection.cs`, `AddHostOpenTelemetry`: `AddSource(DiagnosticHeaders.DefaultListenerName)`; no MassTransit meter |

## Registration as it is

```csharp
services.AddMassTransit(busConfig =>
{
    busConfig.SetKebabCaseEndpointNameFormatter();

    busConfig.AddConsumer<ShipmentCreatedConsumer>()
        .Endpoint(c => c.InstanceId = ActivityServiceName);     // "stock-service" -> queue shipment-created-stock-service

    busConfig.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(new Uri(rabbitMqConnectionString));
        cfg.UseMessageRetry(r => r.Exponential(10, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(5)));
        cfg.ConfigureEndpoints(context);
    });
});
```

- `ActivityServiceName` is `stock-service`, `carrier-service` and `shipment-service`. A new consumer in
  Shipments copies the same `.Endpoint(c => c.InstanceId = ActivityServiceName)` line.
- The retry is bus-wide, 10 attempts from 5 s up to 60 s, no exception filter. For a new consumer,
  prefer business failures that don't throw; changing the bus-wide policy affects every consumer of the
  service, so do it as its own change (or per endpoint) and say so.

## Recipe: a new event from Stocks to Shipments

1. Contract: `src/Stocks/StockService.PublicApi/` (for example `Events/StockReservationFailedEvent.cs`),
   `sealed record`, `OrderId` plus failure codes. No receiver email (the existing `ShipmentCreatedEvent`
   carries one; don't repeat that).
2. Publisher: the Stocks consumer gets the handler's `Result` errors. Publish the new event with
   `context.Publish` when the errors are business errors (`Stocks.ProductNotFound`,
   `Stocks.InsufficientStocks`); keep throwing for infrastructure errors. Validation errors are a bad
   message: log and return, or publish too if Shipments must cancel in that case.
3. Duplicates: `DecreaseStock` returns success for an order already in `ProcessedOrders`, so a duplicate
   after success publishes nothing. To make a duplicate after a failure answer the same way, record the
   outcome (a new column plus a migration, command in `AGENTS.md`) or re-check and publish again.
4. Consumer: `src/Shipments/ShipmentService.Features/Events/StockReservationFailedConsumer.cs`. Load the
   shipment by `OrderId`; unknown order: log Warning and return; already cancelled: return; otherwise
   `shipment.Cancel()`, and if it returns an error (delivered), log and return. `SaveChangesAsync`.
5. Register it in Shipments' `AddMessageQueue` with `InstanceId = ActivityServiceName`.
6. Tests (below) and the coverage table in `src/TESTING.md`.

## Known issues in the template (report, don't fix inside a feature)

- `DecreaseStock` changes `AvailableQuantity` with read-modify-write and no concurrency token: two
  different orders for the same product can lose an update.
- The retry policy above, on every service.
- No `AddMeter("MassTransit")`, so no bus metrics.
- `ShipmentCreatedEvent` carries `ReceiverEmail`, and the Carriers consumer forwards it.
- Stocks' consumer logs `{@Errors}`, which serializes whole error objects into the log.

## Tests

- `src/Stocks/StockService.Tests.Integration/Configuration/StockWebApplicationFactory.cs` and the
  Shipments one start PostgreSQL and RabbitMQ containers; the host's real bus connects to them. There is
  no test harness.
- `WaitForConditionAsync(condition, timeout)` on the factory polls every 200 ms (default 20 s).
- `ConsumedMessageCounter<T>` (Stocks tests) is an `IConsumeMessageObserver<T>` attached with
  `bus.ConnectConsumeMessageObserver(...)`; it counts `PostConsume` for a predicate. Copy it into the
  Shipments test project for the new consumer.
- `DecreaseStockTests.Should_decrease_stock_once_when_shipment_created_event_is_delivered_twice`
  publishes the same event twice and waits up to 60 s: the concurrent copy hits the unique index and
  waits for the 5 s retry.
- Collections: `[Collection("StockTests")]` / `[Collection("ShipmentTests")]` through `BaseTest`, which
  resets the database before each test. Test names: `Should_<result>_when_<condition>`, Shouldly.
- Shipments tests publish with `Factory.Services.GetRequiredService<IPublishEndpoint>()` and poll the
  `ShipmentsDbContext`; seed a shipment through the API or the DbContext first.
- Build `dotnet build src/Microservices.slnx` (no `-warnaserror`: existing warnings), tests
  `dotnet test src/Microservices.slnx` with Docker running.
