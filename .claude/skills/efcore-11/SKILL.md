---
name: efcore-11
description: >
  Write EF Core 11 (.NET 11) code with the new APIs and behavior: FullJoin and tuple-returning joins,
  MaxBy/MinBy translation, complex types on TPT/TPC with keys and indexes on nested and JSON paths,
  lambda chaining for complex properties, SQL Server vector indexes and VectorSearch, full-text
  catalogs and FreeTextTable/ContainsTable, hybrid search, JSON_CONTAINS, temporal period CLR
  properties, and the new migrations tooling (database update --add, .config/dotnet-ef.json, --context "*").
  USE FOR: "full outer join", "FULL JOIN in EF Core", "MaxBy", "complex type index", "vector search",
  "hybrid search", "full-text search EF Core", "dotnet ef config file", "migrations for all
  DbContexts", "EF Core 11", in projects using EF Core 11 / net11.0.
  DO NOT USE FOR: EF Core 10 or earlier, EF6, Dapper, or the .NET 10 -> 11 upgrade itself (use
  Microsoft's migrate-dotnet10-to-dotnet11 skill and then this skill for new APIs).
---

# EF Core 11

EF Core 11 requires the .NET 11 SDK and runtime. Package versions are `11.0.x`.
Code in `examples/` compiles on SDK 11.0.100-rc.2. The SQLite parts were run against a real database.

## Queries

**FullJoin** (new .NET 11 LINQ operator, translated to SQL `FULL JOIN`):

```csharp
var rows = await dbContext.Orders
    .FullJoin(
        dbContext.Shipments,
        order => order.Id,
        shipment => shipment.OrderId,
        (order, shipment) => new OrderShipmentRow(order.Number, shipment.Number))
    .ToListAsync(ct);
```

- Both sides can be `null` in the selector. Use nullable DTO members.
- `LeftJoin`/`RightJoin` (EF Core 10) keep working. In-memory LINQ also has tuple-returning overloads
  (`orders.LeftJoin(shipments, o => o.Id, s => s.OrderId)` yields `(order, shipment)` tuples).
- SQLite supports `FULL JOIN` since 3.39.

**MaxBy / MinBy** return the whole entity:

```csharp
var topCustomer = await dbContext.Customers.MaxByAsync(c => c.Orders.Count(), ct);
var smallest = await dbContext.Orders.MinByAsync(o => o.Amount, ct);
```

Don't write `OrderByDescending(...).FirstOrDefaultAsync()` for this anymore.

**Free improvements, no code change:** split queries drop unneeded to-one joins, reference keys leave
`ORDER BY` (29% / 22% faster in EF team benchmarks), no-op `CAST`s are stripped so indexes are used, and
`GroupBy` translates more shapes.

**JSON:** `EF.Functions.JsonPathExists(json, "$.path")` (SQL Server 2022+). On SQL Server 2025
(`UseCompatibilityLevel(170)`), `Contains` over primitive collections uses `JSON_CONTAINS`, and
`EF.Functions.JsonContains(json, value, "$.path")` is available (experimental, see gotchas).

## Complex types

```csharp
modelBuilder.Entity<Customer>().HasIndex(c => c.Address.PostalCode);   // index on a nested property

modelBuilder.Entity<Order>().ComplexCollection(o => o.Lines, b => b.ToJson());
modelBuilder.Entity<Order>().HasIndex("Lines[].Sku");                   // index on a JSON collection path

modelBuilder.Entity<Product>()
    .Property(p => p.Details.Description)                                // lambda chaining, no ComplexProperty()
    .HasMaxLength(500);

modelBuilder.Entity<PhysicalProduct>();                                  // register concrete types for TPT
modelBuilder.Entity<DigitalProduct>();
modelBuilder.Entity<Product>()
    .UseTptMappingStrategy()
    .ComplexProperty(p => p.Details, b => b.ToJson());                   // complex/JSON now works with TPT/TPC
```

- Keys can also use nested complex properties: `HasKey(c => c.CustomerId.Value)`.
- Complex types are fully supported in Cosmos DB too. Prefer complex types over owned types for value objects.
- Owned JSON collections without an explicit key are obsolete.

## SQL Server 2025 features

See `references/sql-server.md` for full code: vector indexes + `VectorSearch().WithApproximate()`,
full-text catalog/index in migrations, `FreeTextTable`/`ContainsTable`, hybrid search with `FullJoin`,
JSON indexes, temporal period properties mapped to CLR properties, `DateTimeOffset` translations and
`EF.Functions.DateTrunc`.

## Migrations and tooling

See `references/migrations-and-breaking-changes.md`. Key facts:
- `dotnet ef database update AddShipments --add` creates, compiles (Roslyn) and applies a migration in one step.
- `.config/dotnet-ef.json` stores default `project`, `startupProject`, `context`, `framework`, etc.
- `--context "*"` runs `migrations list`, `migrations script`, `database update`, `database drop` for all contexts.
- `migrations remove --offline` / `--connection`, `database drop --connection`.
- The model snapshot records the latest migration id, so diverged branches cause a git merge conflict.
- `.ExcludeForeignKeyFromMigrations()` keeps the relationship in the model but skips the FK constraint.
- The CLI writes logs to stderr; stdout holds only the command output (pipe `migrations script` safely).

## Gotchas Claude gets wrong

- `VectorSearch`, `WithApproximate`, `HasVectorIndex` are experimental: the build FAILS with `EF9105`
  until you suppress it (`#pragma warning disable EF9105` or `<NoWarn>EF9105</NoWarn>`).
  `EF.Functions.JsonContains` fails with `EF9106`. Tell the user why you suppress them.
- `FreeTextTable` / `ContainsTable` need explicit type arguments (`FreeTextTable<CatalogItem, int>(...)`) and return
  `FullTextSearchResult<TKey>` with `Key` and `Rank`, NOT the entity. Join back on the key. The `r.Value`
  sample in some docs does not compile on RC2.
- TPT/TPC with an abstract base needs the concrete types in the model (`modelBuilder.Entity<Derived>()` or
  a `DbSet`). Otherwise: "cannot be instantiated because its corresponding CLR type is abstract".
- `UseSqlServer` defaults to compatibility level 160 (SQL Server 2022). Set `UseCompatibilityLevel(170)` for
  SQL Server 2025 features, or a lower level for older servers.
- `SqlVector<T>` properties are NOT loaded by default anymore. Project them explicitly when you need the vector.
- EF Core 11 throws by default when no migrations are found.
- Cosmos: Newtonsoft.Json is gone, the `__jObject` shadow property is removed, unmapped JSON properties are not
  preserved, sync I/O is removed, `undefined` projections throw.
- Microsoft.Data.SqlClient was updated to 7.0.

## Examples

- `examples/Entities.cs`, `examples/AppDbContext.cs`: complex types, JSON collection index, TPT, FK exclusion.
- `examples/CatalogDbContext.cs`: vector index, full-text catalog/index, temporal CLR period properties.
- `examples/Queries.cs`: FullJoin, MaxBy/MinBy, VectorSearch, FreeTextTable join, JSON functions, temporal, DateTrunc.
