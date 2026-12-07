# EF Core 11: Migrations Tooling and Breaking Changes

## Create and apply in one step

```bash
dotnet ef database update AddShipmentTracking --add
dotnet ef database update AddProducts --add --output-dir Migrations/Products --namespace MyApp.Migrations
```

The migration is scaffolded, compiled with Roslyn at runtime and applied. Files are still written to disk.
PowerShell: `Update-Database -Migration AddShipmentTracking -Add`.

## Configuration file

`dotnet ef` walks up from the current directory and loads the first `.config/dotnet-ef.json`:

```json
{
  "project": "src/Shipments.Infrastructure",
  "startupProject": "src/Shipments.Api",
  "context": "ShipmentsDbContext",
  "framework": "net11.0",
  "configuration": "Debug",
  "verbose": false
}
```

- Paths are relative to the parent of the `.config` folder.
- Command-line options win over the file.
- Other keys: `runtime`, `noColor`, `prefixOutput`.

## All contexts at once

```bash
dotnet ef migrations list --context "*"
dotnet ef migrations script --context "*"
dotnet ef database update --context "*"
dotnet ef database drop --context "*"
```

`migrations add` still needs one context.

## Remove and drop without a configured connection

```bash
dotnet ef migrations remove --connection "Server=...;Database=Shipments;..."
dotnet ef migrations remove --offline          # don't touch the database
dotnet ef migrations remove --force            # revert and remove an applied migration
dotnet ef database drop --connection "Server=...;Database=Shipments;..." --force
```

`--offline` and `--force` can't be combined.

## Other tooling changes

- PMC: `Add-Migration X -NoBuild`, `Update-Database -NoBuild`.
- The model snapshot stores the latest migration id: two branches adding migrations produce a git merge conflict.
  Resolve it by discarding one migration tree and creating a new unified migration.
- Logs go to stderr; stdout has only the result (`dotnet ef migrations script > script.sql` is clean).
- Analyzer warns when `ToAsyncEnumerable` is used instead of `AsAsyncEnumerable` on EF queries.
- `ExcludeForeignKeyFromMigrations()`:

```csharp
modelBuilder.Entity<Shipment>()
    .HasOne<Order>()
    .WithMany()
    .HasForeignKey(s => s.OrderId)
    .ExcludeForeignKeyFromMigrations();
```

The relationship works for queries and change tracking; only the database FK constraint is skipped
(the index is still created).

## Breaking changes (EF Core 11)

High impact:
- Cosmos: unmapped JSON properties are no longer preserved on round-trip.

Medium impact:
- Cosmos: sync I/O is fully removed (use async methods).
- Microsoft.Data.SqlClient updated to 7.0.
- Cosmos: illegal id characters are no longer escaped.
- Cosmos: projections that evaluate to `undefined` throw `InvalidOperationException` (use `EF.Functions.IsDefined` /
  `CoalesceUndefined`).

Low impact:
- Cosmos: `__jObject` shadow property removed; serialization uses System.Text.Json.
- `UseSqlServer` defaults to compatibility level 160 (SQL Server 2022): `LEAST`/`GREATEST` and other 2022
  translations are on by default. Call `UseCompatibilityLevel(...)` for older servers.
- EF Core throws by default when no migrations are found.
- `EFOptimizeContext` MSBuild property removed.
- EF tools packages no longer reference `Microsoft.EntityFrameworkCore.Design`.
- `SqlVector` properties are not loaded by default.
- Cosmos: empty owned collections return an empty collection instead of `null`; default discriminator property
  is named `Discriminator`; floating-point values are truncated when materialized to fixed-point types.
- Owned JSON collections without an explicit key are obsolete.
- `Property(...)` no longer configures primitive collections (use `PrimitiveCollection(...)`).
- Split queries throw when concurrent modifications are detected.

Full list: https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/breaking-changes
