# EF Core 11: SQL Server Features

All code compiles on EF Core 11 RC2 with `Microsoft.EntityFrameworkCore.SqlServer` 11.0.0-rc.2.

## Vector index and approximate search (SQL Server 2025, experimental)

```csharp
#pragma warning disable EF9105 // VectorSearch APIs are experimental in EF Core 11

public sealed class CatalogItem
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public SqlVector<float> Embedding { get; set; }   // Microsoft.Data.SqlTypes
}

modelBuilder.Entity<CatalogItem>()
    .HasVectorIndex(i => i.Embedding, "cosine");

var results = await dbContext.CatalogItems
    .VectorSearch(i => i.Embedding, queryEmbedding, "cosine")
    .OrderBy(r => r.Distance)
    .Take(5)
    .WithApproximate()          // ANN over the vector index; omit for exact kNN
    .ToListAsync(ct);

var items = results.Select(r => r.Value).ToList();   // VectorSearchResult<T>: Value + Distance
```

`EF.Functions.VectorDistance()` (EF Core 10) still does exact distance.
Vector columns are no longer included when materializing entities (9x faster locally, 22x on Azure SQL in
EF benchmarks). Select them explicitly when needed.

## Full-text search

Catalog and index are created by migrations:

```csharp
modelBuilder.HasFullTextCatalog("ftCatalog");

modelBuilder.Entity<CatalogItem>()
    .HasFullTextIndex(i => i.Description)
    .UseKeyIndex("PK_CatalogItems")
    .UseCatalog("ftCatalog");
```

Ranked table-valued functions. Type arguments are required, and the result has `Key` and `Rank`:

```csharp
var ranked = await dbContext.CatalogItems
    .FreeTextTable<CatalogItem, int>("wireless headphones", i => i.Description, topN: 10)
    .Join(dbContext.CatalogItems, r => r.Key, i => i.Id, (r, i) => new RankedItem(i.Name, r.Rank))
    .OrderByDescending(r => r.Rank)
    .ToListAsync(ct);
```

`ContainsTable<T, TKey>(...)` has the same shape. The predicate forms `EF.Functions.FreeText()` /
`EF.Functions.Contains()` still exist.

## Hybrid search

Combine `FreeTextTable` (keyword match) and `VectorSearch` (semantic match) with `FullJoin`, then merge
the rankings (for example reciprocal rank fusion: `1.0 / (k + rank)`). `FullJoin` keeps rows that only one
side found. Microsoft's full sample:
https://learn.microsoft.com/en-us/ef/core/providers/sql-server/vector-search#hybrid-search

## JSON

```csharp
#pragma warning disable EF9106 // JsonContains is experimental

dbContext.CatalogItems
    .Where(i => EF.Functions.JsonPathExists(i.Metadata!, "$.color"))
    .Where(i => EF.Functions.JsonContains(i.Metadata!, "red", "$.color") == 1);
```

- `JsonPathExists` translates to `JSON_PATH_EXISTS` (SQL Server 2022+).
- With `UseSqlServer(conn, o => o.UseCompatibilityLevel(170))`, `Contains` over primitive collections stored as
  JSON translates to `JSON_CONTAINS` (only when one side is known non-nullable).
- JSON indexes: map the complex type with `ToJson().HasColumnType("json")` and use
  `HasIndex("Contact.Address.City")`.

## Temporal tables: period columns as CLR properties

```csharp
public sealed class Employee
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
}

modelBuilder.Entity<Employee>()
    .ToTable("Employees", b => b.IsTemporal(t =>
    {
        t.HasPeriodStart(e => e.PeriodStart);
        t.HasPeriodEnd(e => e.PeriodEnd);
    }));

var history = await dbContext.Employees.TemporalAll().OrderBy(e => e.PeriodStart).ToListAsync(ct);
```

No `EF.Property<DateTime>(e, "PeriodStart")` needed anymore.

## Date and time

- `EF.Functions.DateTrunc("day", value)` maps to `DATETRUNC` for `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`.
- `DateTimeOffset.DateTime`, `.UtcDateTime`, `.LocalDateTime`, `.Offset.TotalMinutes`, `.ToOffset(...)` and
  `new DateTimeOffset(dateTime[, offset])` are translated.
