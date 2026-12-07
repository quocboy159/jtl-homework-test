# The free modular monolith template: the target shape, already without MediatR

The free template that ships with this pack has no MediatR. Use it as the reference for the target
shape when you migrate a repo that looks like it (or one generated from an older MediatR variant of the
same layout). Paths below are from the template; if the repo changed since, trust the repo.

## Layout

```
Carriers/   Modules.Carriers.{Domain,Infrastructure,Features,PublicApi}
Shipments/  Modules.Shipments.{Domain,Infrastructure,Features}
Stocks/     Modules.Stocks.{Domain,Infrastructure,Features,PublicApi}
Common/     Modules.Common.Features          (EndpointResultsExtensions.ToProblem for ErrorOr)
ModularMonolith.Host/                        (Program.cs: Add<Module>Module().Add<Module>Infrastructure(), MapCarter())
```

Endpoints are Carter `ICarterModule` classes; handlers return `ErrorOr<T>`; validators are
FluentValidation; EF Core uses Npgsql with snake_case naming.

## Where the MediatR replacements live

| Piece | Path in the template |
|---|---|
| Marker interfaces | `Shipments/Modules.Shipments.Features/Abstractions/IHandler.cs`, `IEvent.cs`, `IEventHandler.cs` |
| Assembly scan | `Shipments/Modules.Shipments.Features/Extensions/HandlerRegistrationExtensions.cs` (`RegisterHandlersFromAssemblyContaining`) |
| Event publisher | `Shipments/Modules.Shipments.Features/Events/EventPublisher.cs`, `IEventPublisher.cs` |
| Event and handlers | `Events/ShipmentCreatedEvent.cs`, `Events/Handlers/CreateCarrierEventHandler.cs`, `UpdateStockEventHandler.cs` |
| One use case | `Features/CreateShipment/CreateShipment.cs` (request record + endpoint), `CreateShipment.Handler.cs`, `.Mapping.cs`, `.Validators.cs` |
| Registration | `Shipments/Modules.Shipments.Features/DependencyInjection.cs` (`AddShipmentsModule`) |
| Cross-module calls | `IStockModuleApi`, `ICarrierModuleApi` in `PublicApi`, implemented by `StockModuleApi`/`CarrierModuleApi` in the owning module's `Features` |

Handler convention: an `internal interface ICreateShipmentHandler : IHandler` with
`HandleAsync(CreateShipmentRequest, CancellationToken)` plus an `internal sealed class CreateShipmentHandler`.
The endpoint injects the interface and calls the validator explicitly before the handler. The command
record is gone; the request record goes straight to the handler.

## Check these two spots in your copy

1. `RegisterHandlersFromAssemblyContaining` registers a handler only through an interface that extends
   `IHandler`. A class that implements `IHandler` directly is skipped silently, and its endpoint then
   throws "Failure to infer one or more parameters" when the endpoints are built. Either keep the interface-per-handler
   convention everywhere or add the concrete-type fallback from `examples/HandlerRegistrationExtensions.cs`.
2. `EventPublisher` runs handlers with `Task.WhenAll`. If it catches inside `ExecuteHandlerAsync` and then
   reads `task.Exception`, handler failures never reach `CreateShipmentHandler`, which returns 200 even
   when the stock update failed. Check the version you have; if it has that shape, collect exceptions from
   the task results, or switch to the sequential publisher in `examples/EventPublisher.cs`. Both event
   handlers call other modules' APIs, each on its own `DbContext`, so the parallel run itself is safe
   here; it would not be if two handlers used `ShipmentsDbContext`.

## Migrating a MediatR copy of this layout

1. Add `Abstractions/`, `Extensions/HandlerRegistrationExtensions.cs` and `Events/` to the module's
   `Features` project (or to `Modules.Common.Features` if several modules need them; one copy only).
2. Per use case: add `<UseCase>.Handler.cs`, change the endpoint parameter from `IMediator` to the
   handler, delete the command record and `MapToCommand`, change `MapToShipment` to take the request.
3. `DependencyInjection.cs`: replace `AddMediatR(...)` with the scan and `AddScoped<IEventPublisher, EventPublisher>()`.
4. Remove `<PackageReference Include="MediatR" ... />` from `Modules.Shipments.Features.csproj`.
5. `dotnet build` the solution and `dotnet package list --include-transitive`.
