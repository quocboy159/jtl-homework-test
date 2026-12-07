# Wolverine in the templates

Only the microservices template has a message broker (MassTransit 8.5.2 on RabbitMQ). The vertical-slices
and modular-monolith templates have none: their events are in process (see
dotnet-cross-module-communication). Paths below are from the .NET 10 microservices template; if the repo
changed since, trust the repo.

## microservices: what talks to what

- `ShipmentService` publishes `ShipmentCreatedEvent` (`src/Shipments/ShipmentService.PublicApi/ShipmentCreatedEvent.cs`)
  with `IPublishEndpoint` after `SaveChanges` (`Features/CreateShipment/CreateShipment.Handler.cs`).
- `StockService` consumes it in `StockService.Features/Events/ShipmentCreatedConsumer.cs` and calls
  `IDecreaseStockHandler` (`Features/DecreaseStock/DecreaseStock.Handler.cs`), which skips orders already in
  `ProcessedOrders` (unique index on `OrderId`, `StockService.Infrastructure/Database/Mapping/ProcessedOrderConfiguration.cs`).
- `CarrierService` consumes the same event in `CarrierService.Features/Events/ShipmentCreatedConsumer.cs`.
- Every service registers MassTransit in `<X>Service.Features/DependencyInjection.cs` (`AddMessageQueue`):
  kebab-case endpoint names with `InstanceId = <service name>`, so queues are `shipment-created-stock-service`
  and `shipment-created-carrier-service`, and `UseMessageRetry(r => r.Exponential(10, 5 s, 60 s, 5 s))` with
  no exception filter.

## Recipe: move the Stocks consumer to Wolverine

Files to change (all verified: the solution builds and all 123 tests pass afterwards).

| File | Change |
|---|---|
| `src/Directory.Packages.props` | Add `WolverineFx.RabbitMQ` and `WolverineFx.RuntimeCompilation`, `Version="[6.64.0,7.0.0)"` |
| `src/Stocks/StockService.Features/StockService.Features.csproj` | Replace `MassTransit.RabbitMQ` with the two Wolverine packages |
| `src/Stocks/StockService.Infrastructure/StockService.Infrastructure.csproj` | Remove the unused `MassTransit.RabbitMQ` reference |
| `src/Stocks/StockService.Features/DependencyInjection.cs` | `AddMessageQueue` with `AddWolverine` (`examples/DependencyInjection.cs`) |
| `src/Stocks/StockService.Features/Events/ShipmentCreatedConsumer.cs` | Delete; add `Events/ShipmentCreatedHandler.cs` (`examples/ShipmentCreatedHandler.cs`) |
| `src/Stocks/StockService.Features/Features/DecreaseStock/DecreaseStock.Handler.cs` | Catch the unique violation on `ProcessedOrders` as success (`examples/DecreaseStock.Handler.cs`) |
| `src/Common/Common.Infrastructure/DependencyInjection.cs` | `.AddSource("Wolverine")` in tracing, `.AddMeter("Wolverine*")` in metrics |
| `src/Stocks/StockService.Tests.Integration/StockService.Tests.Integration.csproj` | Add `MassTransit.RabbitMQ` (the test plays the Shipments publisher) |
| `src/Stocks/StockService.Tests.Integration/Configuration/StockWebApplicationFactory.cs` | MassTransit publisher bus, tracked-session helper, queue helpers (`examples/StockWebApplicationFactory.cs`) |
| `src/Stocks/StockService.Tests.Integration/Configuration/ConsumedMessageCounter.cs` | Delete (MassTransit observer, no longer used) |
| `src/Stocks/StockService.Tests.Integration/DecreaseStockTests.cs` | Event tests through the broker (`examples/DecreaseStockTests.cs`) |
| `AGENTS.md` | Stack line and "Events" convention: Stocks consumes with Wolverine, others publish/consume with MassTransit |

What stays:
- Shipments and Carriers: no change. Carriers keeps its queue and still receives every event
  (`CarrierService.Tests.Integration/ShipmentCreatedConsumerTests.cs` keeps passing).
- `Common.Infrastructure` keeps its `MassTransit` package: it uses `MassTransit.Logging.DiagnosticHeaders.DefaultListenerName`
  as a trace source name for the other services. No bus is registered in Stocks. If you want no MassTransit
  assembly in Stocks at all, replace the constant with the string `"MassTransit"` and move the package
  reference to the Shipments and Carriers projects.
- `ShipmentService.PublicApi` stays the contract. Stocks already references it.
- `AppHost.cs`: unchanged. Stocks already has `.WithReference(rabbitMq).WaitFor(rabbitMq)`, so
  `AutoProvision` finds the broker.

Template specifics that matter:
- `IDecreaseStockHandler : IHandler` and `DecreaseStockHandler` are public, and `HandleAsync(DecreaseStockRequest, ct)`
  matches Wolverine's conventions. Exclude by `Common.Domain.Handlers.IHandler`.
- `StocksDbContext` is registered with `AddDbContext(x => x.UseNpgsql(...))` (a lambda), so the generated
  handler needs `opts.CodeGeneration.AlwaysUseServiceLocationFor<IDecreaseStockHandler>()`.
- `DecreaseStockHandler` returns `Result<Success>`. The Wolverine handler logs errors and returns `Task`;
  `Stocks.ProductNotFound` and `Stocks.InsufficientStocks` are acknowledged, not retried (the old MassTransit
  consumer did the same).
- The old 10-attempt exponential retry is replaced by transient-only retry (`NpgsqlException.IsTransient`,
  `TimeoutException`) with three short cooldowns, then `stock-service.shipment-created.errors`.
- Tests run the host in Production with one shared `StockWebApplicationFactory` (collection fixture) and
  connection strings in environment variables. That works because there is one host per test process.
- Test names: `Should_<result>_when_<condition>`; update `src/TESTING.md` when you add tests.
- Build: `dotnet build src/Microservices.slnx` (no `-warnaserror`; add no new warnings). Tests:
  `dotnet test src/Microservices.slnx` with Docker running.

## Known template issues (not fixed by this skill)

- `DecreaseStock` decreases quantities with read-modify-write and no concurrency token. One inline listener
  per instance processes one message at a time, but two Stocks instances can still lose an update.
- `ShipmentCreatedEvent` carries the receiver email to every consumer; Stocks doesn't need it.
- In existing environments the old queue `shipment-created-stock-service` (and its `_error`/`_skipped`)
  stays bound after the switch. Drain and delete it (`references/masstransit-interop.md`). The Aspire
  RabbitMQ container has no data volume, so local runs start clean.
