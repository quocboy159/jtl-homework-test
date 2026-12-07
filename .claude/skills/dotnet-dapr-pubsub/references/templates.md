# Dapr pub/sub in the microservices template

The vertical-slices and modular-monolith templates are one process each: use in-process events there,
not Dapr. This file covers the microservices template (.NET 10 branch): Users, Shipments, Stocks and
Carriers behind a YARP gateway, MassTransit 8 on RabbitMQ, Aspire AppHost. If the repo changed since,
trust the repo.

## Where things are

| Need | Path |
|---|---|
| Event + pubsub/topic constants | `src/Shipments/ShipmentService.PublicApi/` (Stocks.Features already references it) |
| Cancel route | `RouteConsts.CancelShipment` = `/api/shipments/cancel/{shipmentNumber}` (exists, unused) |
| Cancel rule | `Shipment.Cancel()` returns `Result<Success>`, rejects Delivered, Received, Cancelled |
| Policy | `ShipmentPolicyConsts.UpdatePolicy` (`shipments:update`, Admin and Manager) |
| Errors | `Features/Shared/Errors/ShipmentErrors.cs`, `ErrorType.Unavailable` maps to 503 in `ToProblem()` |
| Shipments DI | `ShipmentService.Features/DependencyInjection.cs` (`AddShipmentService`) |
| Stocks DI / host | `StockService.Features/DependencyInjection.cs`, `StockService.Host/Program.cs` |
| Idempotency table | `ProcessedOrders` (`OrderId` unique), written by `DecreaseStock.Handler.cs` |
| Packages | `src/Directory.Packages.props` (central): add `Dapr.AspNetCore` 1.19.1 |
| Ports (`launchSettings.json`, profile http) | Shipments 5005, Stocks 5152 (HTTPS 7230/7270: never for `--app-port`) |
| Gateway | `src/Shipping.Gateway.Host/appsettings.json`: Stocks routes are an explicit list, so a new Stocks `/events/...` route is not public; Shipments uses `{**catch-all}` under `/api/shipments` |
| AppHost | `src/Microservices.AppHost/AppHost.cs`: `rabbitMq = builder.AddRabbitMQ("RabbitMq")`, project names `stock-service`, `shipment-service` |

## Recipe

1. `ShipmentService.PublicApi`: `ShipmentsPubSub` constants and `ShipmentCancelledEvent` (ids,
   order id, products and quantities; no receiver email or address).
2. Shipments: `Features/CancelShipment/` with `.Endpoint.cs` and `.Handler.cs` like the other features
   (`IApiEndpoint`, `ICancelShipmentHandler : IHandler`, `Result<T>`, errors in `ShipmentErrors`).
   `services.AddDaprClient()` in `AddShipmentService`. Publish after `SaveChangesAsync`; a
   `DaprException` returns a new `ShipmentErrors.EventPublishFailed()` with `Error.Unavailable` (503).
   Already cancelled: republish, don't fail.
3. Stocks: add `RestoredAt` (nullable) to `ProcessedOrder`, plus a migration (`dotnet ef migrations add
   AddProcessedOrderRestoredAt --project src/Stocks/StockService.Infrastructure --startup-project
   src/Stocks/StockService.Host --context StocksDbContext --output-dir Database/Migrations`).
   `Features/RestoreStock/` with the handler; the subscriber endpoint as an `IApiEndpoint` with
   `.WithTopic(...)` and `.RequireAuthorization(<sidecar policy>)`.
4. `StockService.Host/Program.cs`: `app.UseCloudEvents()` and `app.MapSubscribeHandler()` next to
   `MapApiEndpoints()`. Authentication: `AddAuthentication().AddDapr()` + `AddAuthorization(o => o.AddDapr(...))`
   beside the JWT setup in `Common.Infrastructure` (there is no fallback policy, so `/dapr/subscribe`
   stays anonymous).
5. `dapr/components/` at the repo root: `pubsub.yaml`, `resiliency.yaml` (copy from examples). The
   existing MassTransit exchanges and queues are untouched: Dapr creates `shipment-cancelled` and
   `stock-service-shipment-cancelled`.
6. AppHost: `WithDaprRunSidecar` (examples/AppHost.cs) on `stock-service` and `shipment-service`.
   Leave the MassTransit `WithReference(rabbitMq)` as is.
7. README or `api_requests/Shipments/CancelShipment.http` + the `dapr run` commands from running.md.

Fix in the same change: `DecreaseStock.Handler.cs` sets `stock.AvailableQuantity -= ...` after a read
(read-modify-write, no concurrency token). A restore that runs between its read and its save is lost.
Switch it to a relative `ExecuteUpdateAsync` or add a concurrency token, or note it as a known risk.

## Tests

- `StockService.Tests.Integration`: `StockWebApplicationFactory` (Postgres + RabbitMQ Testcontainers,
  Production environment, env vars set in `InitializeAsync`). Add `APP_API_TOKEN` there. New
  `RestoreStockTests.cs` with the table from testing.md, using `SeedProductStockAsync` and
  `GetAvailableQuantityAsync`. Seed `ProcessedOrders` through the DbContext.
- `ShipmentService.Tests.Integration`: `ShipmentWebApplicationFactory` uses `ConfigureTestServices`
  already; replace `DaprClient` there. NSubstitute is declared in `Directory.Packages.props` but not
  referenced by a test project yet: add `<PackageReference Include="NSubstitute" />`.
  `CancelShipmentTests.cs`: 204 + one publish, 404 unknown, 400 delivered, 401, 403 (customer token),
  503 on `DaprException` with the status saved as Cancelled.
- Names `Should_<result>_when_<condition>`, Shouldly, update `src/TESTING.md`.
- Build `dotnet build src/Microservices.slnx` (plain, `-warnaserror` fails on existing warnings);
  tests `dotnet test src/Microservices.slnx` (Docker running).
