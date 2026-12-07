# Mapping in the free modular monolith template

Read this when the repo has the free template's layout: `ModularMonolith.Host`, modules `Carriers`,
`Shipments`, `Stocks`, each split into `Modules.<Module>.{Domain,Infrastructure,Features,PublicApi}`, plus
`Modules.Common.Features`. Endpoints are Carter `ICarterModule` classes, handlers return `ErrorOr<T>`,
FluentValidation validates requests, EF Core uses Npgsql with snake_case naming. No MediatR, no AutoMapper.
If the repo changed since it was generated, trust the repo.

## What the template already does

| Where | Mapping |
|---|---|
| `Shipments/Modules.Shipments.Features/Features/CreateShipment/CreateShipment.Mapping.cs` | `internal static class CreateShipmentMappingExtensions` with `MapToShipment(this CreateShipmentRequest, string shipmentNumber)` and `MapToResponse(this Shipment)` |
| `Features/GetShipmentByNumber/GetShipmentByNumber.Handler.cs` | Loads with `Include(x => x.Items)` and calls `shipment.MapToResponse()` from the CreateShipment namespace |
| `Events/Handlers/CreateCarrierEventHandler.cs` | Private static `CreateCarrierRequest(Shipment)` building the Carriers `PublicApi` contract |
| `Features/CreateShipment/CreateShipment.Handler.cs` | Private static `CreateCheckStockRequest(...)` for the Stocks `PublicApi` contract |
| `Features/Shared/Responses/ShipmentResponse.cs` | Positional record shared by create and get |

So the naming convention in this template is `MapTo<Target>()`, not `ToResponse()`. Keep `MapTo...` in a
repo built from it.

## When AutoMapper shows up in a template-based repo

Usually because code was ported from an older project. Apply the skill with these paths:

1. Response mappings used by several features go to
   `Shipments/Modules.Shipments.Features/Features/Shared/Responses/ShipmentMappingExtensions.cs`
   (`internal static`). Move `MapToResponse` there from `CreateShipment.Mapping.cs` at the same time, so
   GetShipmentByNumber no longer imports the CreateShipment namespace.
2. Feature-only mappings stay in `Features/<Feature>/<Feature>.Mapping.cs`.
3. Projections for list queries: `Features/Shared/Responses/ShipmentProjections.cs` with
   `Expression<Func<Shipment, ...>>` fields, or an inline `Select` in the handler.
4. Mappings to another module's contracts (`Modules.Carriers.PublicApi.Contracts`) stay private static
   methods in the class that calls the other module, as the event handler does today. Never let a
   module's mapper reference another module's entities.
5. Registration: AutoMapper would sit in the module's `DependencyInjection.cs`
   (`Modules.<Module>.Features/DependencyInjection.cs`) or in `ModularMonolith.Host/Program.cs`. Remove it
   there last.
6. Build: `dotnet build ModularMonolith.slnx -warnaserror`. The template has no test projects; for a parity
   test, see `dotnet-write-unit-tests`.

## Things to notice (report, don't fix unasked)

- `ShipmentResponse` exposes the domain value object `Modules.Shipments.Domain.ValueObjects.Address`
  directly. A separate `AddressResponse` record keeps the API contract stable when the domain changes.
  Mention it; change it only if the user agrees, because it is a public contract.
- `GetShipmentByNumber` loads the entity and maps in memory. For one row with its items that is fine. A
  list endpoint should project with `Select` instead.
- `MapToShipment` sets `Status`, `CreatedAt` and `UpdatedAt` in the mapping file. That is acceptable for
  this template; a richer domain would move it to a `Shipment.Create(...)` factory.
