# Strongly typed IDs in the free modular monolith template

Checked against the template source on .NET 10. If the repo was
generated from it and changed since, trust the repo.

## Layout that matters

| What | Where |
|---|---|
| Modules | `Carriers/`, `Shipments/`, `Stocks/`, each `Modules.<M>.{Domain,Infrastructure,Features,PublicApi}` |
| Entities | `Modules.<M>.Domain/Entities/` (public setters, `required` members), value objects in `Domain/ValueObjects/` |
| DbContexts | `Modules.<M>.Infrastructure/Database/<M>DbContext.cs`, all config inline in `OnModelCreating`, schema per module (`DbConsts`) |
| Provider | Npgsql with `UseSnakeCaseNamingConvention()`, migrations per module in `Database/Migrations`, applied by `MigrateAsync()` in `ModularMonolith.Host/Program.cs` |
| Endpoints | Carter `ICarterModule` classes in `Modules.<M>.Features/Features/<UseCase>/` |
| Handlers | `I<UseCase>Handler : IHandler` + sealed class, `ErrorOr<T>` results, `ToProblem()` in `Modules.Common.Features` |
| Cross-module | `ICarrierModuleApi`, `IStockModuleApi` in `PublicApi` with records of `string`/`Guid` |
| Seed data | `ModularMonolith.Host/Seeding/SeedService.cs` (Bogus, assigns `Guid.NewGuid()` ids) |
| Tests | None in the free template |

## Current keys

| Entity | Key | Foreign keys / references |
|---|---|---|
| `Carrier` | `Guid Id` | |
| `CarrierShipment` | `Guid Id` | `Guid CarrierId` (FK), `string OrderId` (external) |
| `Shipment` | `Guid Id`, NOT assigned in `CreateShipment.Mapping.cs` (Npgsql generates it today) | `string OrderId`, `string Carrier` (carrier name) |
| `ShipmentItem` | `long Id`, `ValueGeneratedOnAdd()` | `Guid ShipmentId` |
| `ProductStock` | `Guid Id` | |

Routes use the shipment number (`/api/shipments/{shipmentNumber}`), not the id, so typed route
parameters don't apply; `Number` is the value object candidate.

## Recipe

1. **Carriers first** (smallest, one FK). Add `CarrierId` and `CarrierShipmentId` to
   `Modules.Carriers.Domain/ValueObjects/`. Put `StronglyTypedIdValueConverter` (and `IStronglyTypedId`
   if used) in a shared place both Domain and Infrastructure can see; the template has no shared domain
   project, so either add the interface to each module's Domain or skip the interface and write one
   converter class per ID in each Infrastructure project.
2. `CarriersDbContext`: override `ConfigureConventions`, register both IDs, add `ValueGeneratedNever()`
   to both keys. Keep `OwnsOne(ShippingAddress)` for now; moving it to `ComplexProperty` keeps the same
   columns but is a separate step.
3. `CarrierModuleApi.CreateCarrierShipment`: `Id = CarrierShipmentId.New()`, `CarrierId = carrier.Id`.
   `CreateCarrierShipmentRequest` in PublicApi stays primitive.
4. `SeedService`: `Id = CarrierId.New()` and friends. It is in the Host, which references every module.
5. Build, then verify: `dotnet ef migrations add VerifyTypedIds --project Carriers/Modules.Carriers.Infrastructure
   --startup-project ModularMonolith.Host --context CarriersDbContext`, empty `Up`/`Down`, `dotnet ef migrations remove`
   with the same arguments. The scratch run of this exact pattern (Npgsql + snake_case) gave 0 operations.
6. **Shipments**: `ShipmentId`, `ShipmentItemId(long)`. Add `Id = ShipmentId.New()` to `MapToShipment`:
   with `ValueGeneratedNever()` and no assignment every shipment gets `Guid.Empty` and the second insert
   fails. `ShipmentItem.Id` keeps `ValueGeneratedOnAdd()` (identity still works on Npgsql).
7. Optional value object: `ShipmentNumber` with `Create` returning `ErrorOr<ShipmentNumber>`, converter
   with `HaveMaxLength` only if the column had a length (the template's `number` column is `text`).
8. Stocks: `ProductStockId` the same way. `IStockModuleApi` contracts keep `string` product names.

Don't touch `string OrderId`: orders live outside these modules. A module-local `OrderId` type is fine
later; it must not come from another module's Domain.
