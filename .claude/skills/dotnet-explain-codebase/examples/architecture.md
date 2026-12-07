# Architecture: ModularMonolith

> Generated with the dotnet-explain-codebase skill on 2026-11-30 from a copy without git history (in a
> repo, write the commit sha here). Every claim names a file. "Measured" means seen while running the app;
> "Guess" means not proven by code. Source: the .NET 9 copy of the template, retargeted to net10.0 to
> build and run (SDK 10.0.401, PostgreSQL in Docker).

## In one paragraph

An HTTP API for shipments. One ASP.NET Core host (`ModularMonolith.Host`) loads three modules: Shipments,
Carriers and Stocks. Only Shipments has HTTP endpoints. Creating a shipment checks stock through the
Stocks module, saves the shipment, then raises an in-process event whose handlers decrease stock and
create a carrier shipment. All three modules use one PostgreSQL database, one schema each.

## Read and run, in this order

1. `ModularMonolith.slnx`: 13 projects, no test projects (`dotnet sln ModularMonolith.slnx list`).
2. `ModularMonolith.Host/Program.cs`: module registration, startup migrations, endpoint mapping.
3. `Shipments/Modules.Shipments.Features/Features/CreateShipment/`: the one feature that touches every module.
4. `Stocks/Modules.Stocks.PublicApi/IStockModuleApi.cs` and `Carriers/Modules.Carriers.PublicApi/ICarrierModuleApi.cs`.
5. Run: `docker compose up -d`, then `dotnet run --project ModularMonolith.Host`. Requests to try:
   `ModularMonolith.Host/_requests/*.http`; Swagger UI at `/swagger` in Development.

## Stack

| Area | What | Where |
|---|---|---|
| Runtime | net10.0, `global.json` pins SDK 10.0.100 (`rollForward: latestFeature`); no `Directory.Build.props` or `Directory.Packages.props` (versions per project) | every `*.csproj`, `global.json` |
| Endpoints | Carter 10.0.0, one `ICarterModule` per endpoint, `app.MapCarter()` | `Modules.Shipments.Features.csproj`, `Program.cs` |
| Results | ErrorOr 2.1.1, mapped to ProblemDetails by `ToProblem()` | `Common/Modules.Common.Features/EndpointResultsExtensions.cs` |
| Validation | FluentValidation 12.2.0 (DependencyInjectionExtensions), validator injected into the endpoint | `CreateShipment/CreateShipment.Validators.cs` |
| Data | EF Core 10.0.15 + Npgsql 10.0.4, EFCore.NamingConventions 10.0.1 (snake_case) | `*/Modules.*.Infrastructure.csproj` |
| Logging | Serilog.AspNetCore 10.0.0, console sink, read from `Serilog` config | `Extensions/HostDiExtensions.cs` |
| API docs | Built-in OpenAPI (`AddOpenApi`, `/openapi/v1.json`) + Swashbuckle.AspNetCore.SwaggerUI 10.3.1, Development only | `Program.cs`, `Extensions/HostDiExtensions.cs` |
| Other | Bogus 35.6.5: seed data and shipment numbers (runtime, not only tests) | `CreateShipment.Handler.cs`, `Seeding/SeedService.cs` |

## Projects and modules

```mermaid
flowchart LR
    Host["ModularMonolith.Host"]
    Common["Modules.Common.Features"]
    DB[("PostgreSQL: schemas shipments, carriers, stocks")]
    subgraph shipments_module ["Shipments module"]
        SF["Modules.Shipments.Features"]
        SI["Modules.Shipments.Infrastructure"]
        SD["Modules.Shipments.Domain"]
    end
    subgraph stocks_module ["Stocks module"]
        TF["Modules.Stocks.Features"]
        TP["Modules.Stocks.PublicApi"]
        TI["Modules.Stocks.Infrastructure"]
        TD["Modules.Stocks.Domain"]
    end
    subgraph carriers_module ["Carriers module"]
        CF["Modules.Carriers.Features"]
        CP["Modules.Carriers.PublicApi"]
        CI["Modules.Carriers.Infrastructure"]
        CD["Modules.Carriers.Domain"]
    end
    Host --> SF
    Host --> SI
    Host --> TF
    Host --> CF
    SF --> SI
    SF --> SD
    SF --> Common
    SF --> TP
    SF --> CP
    SI --> SD
    TF --> TP
    TF --> TI
    TF --> TD
    TI --> TD
    CF --> CP
    CF --> CI
    CF --> CD
    CI --> CD
    SI -.-> DB
    TI -.-> DB
    CI -.-> DB
```

Solid arrows: `<ProjectReference>`. Dotted: database access. Module code calls another module only
through its `PublicApi` project; no Features project references another module's Features,
Infrastructure or Domain. The Host is the exception: `SeedService` writes to all three DbContexts.

| Project | Kind | Holds |
|---|---|---|
| `ModularMonolith.Host` | Web host | `Program.cs`, `Extensions/HostDiExtensions.cs`, `Seeding/SeedService.cs`, `_requests/*.http` |
| `Modules.Shipments.Features` | Module features | 3 endpoints + handlers, validators, mapping, in-process events |
| `Modules.Shipments.Infrastructure` | Data | `ShipmentsDbContext`, migrations |
| `Modules.Shipments.Domain` | Domain | `Shipment`, `ShipmentItem`, `ShipmentStatus`, `Address` |
| `Modules.Stocks.Features` | Module features | `StockModuleApi` (implements `IStockModuleApi`), no endpoints |
| `Modules.Stocks.PublicApi` | Contract | `IStockModuleApi`, request/response records |
| `Modules.Stocks.Infrastructure` / `.Domain` | Data / Domain | `StocksDbContext`, migrations / `ProductStock` |
| `Modules.Carriers.Features` | Module features | `CarrierModuleApi` (implements `ICarrierModuleApi`), no endpoints |
| `Modules.Carriers.PublicApi` | Contract | `ICarrierModuleApi`, `CreateCarrierShipmentRequest` |
| `Modules.Carriers.Infrastructure` / `.Domain` | Data / Domain | `CarriersDbContext`, migrations / `Carrier`, `CarrierShipment` |
| `Modules.Common.Features` | Shared | `ToProblem()` only |

## Architecture style

Modular monolith with vertical slices inside the Shipments module.
- Modular monolith: one host, `Modules.<Name>.*` projects per module, `PublicApi` contract projects,
  one DbContext and schema per module (`DbConsts.cs` in each Infrastructure project).
- Vertical slices: `Features/<UseCase>/` folders with endpoint, handler, validator and mapping files.
- No MediatR: handlers are `internal` interfaces marked with `IHandler`, registered by assembly scan
  (`Extensions/HandlerRegistrationExtensions.cs`).
- Shipments has no `PublicApi` project: nothing outside it can call it.

## How modules talk

| From | To | How | Where |
|---|---|---|---|
| Shipments | Stocks | Direct call `IStockModuleApi.CheckStockAsync` before saving | `CreateShipment.Handler.cs` |
| Shipments | Stocks | Event handler calls `UpdateStockAsync(Decrease)` | `Events/Handlers/UpdateStockEventHandler.cs` |
| Shipments | Carriers | Event handler calls `ICarrierModuleApi.CreateShipmentAsync` | `Events/Handlers/CreateCarrierEventHandler.cs` |

Events are in-process only: `EventPublisher` resolves every `IEventHandler<T>` and runs them with
`Task.WhenAll` inside the HTTP request (`Events/EventPublisher.cs`). No message broker, no outbox.

## Data

| DbContext | Schema | Tables | Migrations |
|---|---|---|---|
| `ShipmentsDbContext` | `shipments` | `shipments`, `shipment_items` | `Shipments/Modules.Shipments.Infrastructure/Database/Migrations/` |
| `StocksDbContext` | `stocks` | `product_stocks` (unique `product_name`) | `Stocks/Modules.Stocks.Infrastructure/Database/Migrations/` |
| `CarriersDbContext` | `carriers` | `carriers`, `carrier_shipments` | `Carriers/Modules.Carriers.Infrastructure/Database/Migrations/` |

- All three read the connection string named `Postgres` (`*/DependencyInjection.cs` in Infrastructure).
- Each schema has its own `migration_history` table (`DbConsts.MigrationHistoryTableName`).
- Startup applies all migrations and seeds 4 carriers, 10 shipments and their stocks when the shipments
  table is empty, in every environment (`Program.cs`, `Seeding/SeedService.cs`).

## Configuration and external dependencies

- `appsettings.json` keys: `ConnectionStrings:Postgres`, `Serilog`, `AllowedHosts`. Values not copied.
- `docker-compose.yml`: one `postgres:17` service (container `modular-monolith-postgres`) on port 5432 with a local volume `./docker_data/pgdata`.
- `Properties/launchSettings.json`: profile `https`, `ASPNETCORE_ENVIRONMENT=Development`.
- No authentication, no HTTP clients, no message broker, no cache, no Dockerfile.

## One request end to end: `POST /api/shipments`

1. Route: `CreateShipmentEndpoint.AddRoutes` (`Features/CreateShipment/CreateShipment.cs`), mapped by `app.MapCarter()`.
2. Validation: `CreateShipmentRequestValidator` + `AddressValidator`; failure returns 400 `ValidationProblem`.
3. Handler: `CreateShipmentHandler` (`CreateShipment.Handler.cs`) returns 409 if a shipment for the
   `OrderId` exists, then calls `IStockModuleApi.CheckStockAsync`; missing stock returns 400.
4. Number: `new Faker().Commerce.Ean8()`, a random 8 digit number (not checked for uniqueness).
5. Save: `ShipmentsDbContext.SaveChangesAsync` writes the shipment and items.
6. Event: `ShipmentCreatedEvent` runs `UpdateStockEventHandler` and `CreateCarrierEventHandler` in parallel.
7. Response: 200 with `ShipmentResponse` (`Features/Shared/Responses/ShipmentResponse.cs`).

Measured: with an unknown carrier the response is 500 (`ShipmentProcessingFailed`), but the shipment
stays saved and no `carrier_shipments` row is written. The event runs after `SaveChangesAsync` and there
is no outbox, so a failing handler can't roll the shipment back (`CreateShipment.Handler.cs`).

## Background work

None. No `IHostedService`, `BackgroundService` or scheduler. Startup migration and seeding run
before `app.Run()`.

## Tests

None: no test project in the solution, no `[Fact]` or `[Test]` in the repo. `dotnet build` is the only
check (`dotnet build ModularMonolith.slnx -warnaserror`: 0 warnings, 0 errors).

## Glossary

| Term | Meaning in code | Where |
|---|---|---|
| Shipment | A delivery for one order; one per `OrderId` | `Modules.Shipments.Domain/Entities/Shipment.cs` |
| Shipment number | Public id in routes, random EAN-8 | `CreateShipment.Handler.cs` |
| Shipment status | `Created`, `Processing`, `Dispatched`, `InTransit`, `WaitingCustomer`, `Delivered`, `Cancelled`; any value can be set at any time (measured) | `Enums/ShipmentStatus.cs`, `UpdateShipmentStatus.Handler.cs` |
| Product | Identified by name everywhere; `ProductStock.ProductId` in the Stocks contract holds the name | `Stocks/.../StockModuleApi.cs` |
| Product stock | Available quantity per product name | `Modules.Stocks.Domain/Entities/ProductStock.cs` |
| Carrier | Delivery company by name (`DHL`, `FedEx`, `UPS`, `USPS` seeded), `IsActive` flag | `Modules.Carriers.Domain/Entities/Carrier.cs` |
| Carrier shipment | The carrier's copy of a shipment, linked by `OrderId`, not by shipment id | `Entities/CarrierShipment.cs` |
| Module API | Interface in a `PublicApi` project that other modules call | `IStockModuleApi.cs`, `ICarrierModuleApi.cs` |

## Things that surprise newcomers

- 409 bodies use the message as the error code: `Error.Conflict($"...")` passes it as `code`
  (`CreateShipment.Handler.cs`; measured body key `Shipment for order 'X' already exists`).
- `EnableSensitiveDataLogging()` is on in every environment (`*/Infrastructure/DependencyInjection.cs`).
- The Host references `Modules.Shipments.Infrastructure` directly but gets Carriers and Stocks
  Infrastructure transitively (`ModularMonolith.Host.csproj`).
- `Serilog:Enrich` lists `WithMachineName` and `WithThreadId`, but no enricher package is referenced;
  the app starts without them (measured).

## Questions I could not answer from code

1. Should a failed stock decrease or carrier creation fail the request? Today it is logged only.
2. Who calls `POST /api/shipments/{number}/update-status`, and which status changes are allowed?
3. Is the API meant to run without authentication? Guess: it is a sample and auth was left out.
4. Is a carrier name match meant to be case sensitive (`CarrierModuleApi.cs` compares with `==`)?
5. How is the app deployed? `.dockerignore` exists, but there is no Dockerfile or pipeline.

For a quality review, run dotnet-clean-code-review. For "what should this become", run
dotnet-choose-code-architecture.
