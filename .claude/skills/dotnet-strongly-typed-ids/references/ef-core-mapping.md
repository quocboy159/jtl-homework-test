# EF Core 10 mapping for strongly typed IDs

Measured on EF Core 10.0.15 with SQLite (queries run), SQL Server 10.0.15 and Npgsql 10.0.4 (model and
diff only). Full code: `examples/ShippingDbContext.cs`.

## One converter for every ID

```csharp
public sealed class StronglyTypedIdValueConverter<TId, TValue>()
    : ValueConverter<TId, TValue>(id => id.Value, value => Create(value))
    where TId : struct, IStronglyTypedId<TId, TValue>
    where TValue : notnull
{
    private static TId Create(TValue value) => TId.From(value);
}
```

- `value => TId.From(value)` directly in the lambda fails with CS8927 (expression trees can't access
  static abstract interface members). The private static helper is a normal method call; EF compiles it.
- Without the shared interface, write one class per ID:
  `sealed class ShipmentIdConverter() : ValueConverter<ShipmentId, Guid>(id => id.Value, v => new ShipmentId(v));`
- `ConfigureConventions` needs a converter class with a parameterless constructor
  (`HaveConversion<TConverter>()`); lambdas only work per property (`HasConversion(id => id.Value, v => new(v))`).

## Registering

| Way | When |
|---|---|
| `configurationBuilder.Properties<ShipmentId>().HaveConversion<...>()` per ID | Default. Readable, one line per ID |
| `AddStronglyTypedIdConversions(typeof(ShipmentId).Assembly)` (`examples/StronglyTypedIdConventions.cs`) | 10+ IDs. Uses `Properties(Type)` + `MakeGenericType` |
| `builder.Property(x => x.Id).HasConversion(...)` per property | Only for a column that differs from the rest |

- Pre-convention configuration covers `ShipmentId` and `ShipmentId?` properties (measured: the
  nullable `BackupCarrierId` got the converter and stayed nullable).
- EF never passes `null` to a converter; null in the column is null in the property.
- One `DbContext` per module: each context registers the IDs it maps. Put the converter class in a
  shared infrastructure project if several modules use it.

## Keys, foreign keys, value generation

| Key | Configuration | Who creates the value |
|---|---|---|
| `ShipmentId(Guid)` | `ValueGeneratedNever()` | Domain factory: `ShipmentId.New()` = `Guid.CreateVersion7()` |
| `ShipmentItemId(long)` | `ValueGeneratedOnAdd()` | Database identity / serial / autoincrement |
| `TrackingCode(string)` natural key | `ValueGeneratedNever()` | Caller |

- A converted Guid key gets `ValueGenerated.Never` by convention (measured). Plain Guid keys used
  `SequentialGuidValueGenerator` (SQL Server) or `NpgsqlSequentialGuidValueGenerator` (Npgsql, v7 since
  Npgsql 9). After the change nobody generates the Guid unless the domain does. An unassigned key inserts
  `Guid.Empty`; the second one fails with "another instance with the same key value" (measured).
- Converted integer keys keep identity on SQL Server and Npgsql (0 diff operations, measured). EF Core
  docs: generated values for converted keys need EF Core 7+.
- SQLite: AUTOINCREMENT is not applied by convention to converted keys. Add
  `.UseAutoincrement()` (EF Core 10+) or the diff shows an `AlterColumn` (measured).
- FKs: `HasForeignKey(x => x.CarrierId)` with `CarrierId` on both ends. Nullable FK: `CarrierId?`.
- Guid v7 byte order: sorted by time in .NET `Guid.CompareTo` and big-endian (PostgreSQL `uuid`) order,
  NOT in `SqlGuid` order (SQL Server compares the last 6 bytes first). Measured over 50 values.

## Queries

| Query | Result (measured, SQLite) |
|---|---|
| `Where(x => x.Id == id)` | `WHERE "s"."Id" = @id` |
| `Where(x => ids.Contains(x.Id))` with `List<ShipmentId>` | `IN (@ids1, @ids2)` (EF 10 parameter list) |
| `FindAsync(id)` | Works |
| `Where(x => x.Number == number)` (value object) | Works |
| `ExecuteUpdateAsync(s => s.SetProperty(x => x.BackupCarrierId, backup))` | Works |
| `Where(x => x.Id.Value == guid)` | `InvalidOperationException`: could not be translated |
| `Where(x => x.Number.Value.StartsWith("AB"))` | Could not be translated |
| `Where(x => ((string)(object)x.Number).StartsWith("AB"))` | Works (cast trick; comment it) |
| `FromSql($"... WHERE Id = {id}")` | Throws: no store type mapping for `ShipmentId` |
| `FromSql($"... WHERE Id = {id.Value}")` | Works |

Projections can return typed IDs (`Select(x => new ShipmentSummary(x.Id, x.CarrierId))`).

## Complex types for multi-field value objects

```csharp
entity.ComplexProperty(x => x.Address, a => a.Property(p => p.Zip).HasMaxLength(10));  // Address_Street, Address_City, Address_Zip
entity.ComplexProperty(x => x.ReturnAddress);                                          // Address? -> nullable columns (EF 10)
entity.ComplexProperty(x => x.Details, d => d.ToJson());                               // one JSON column (EF 10)
```

- Works with records that have a private parameterless constructor and `private init` setters.
- Filters on members translate: `x.Address.City == "Springfield"`, and with JSON `"p"."Address" ->> 'City'`.
- `OwnsOne` to `ComplexProperty` with the same column names gave 0 diff operations on SQL Server and Npgsql.

## Verify no schema change

1. With migrations and the tool: `dotnet ef migrations add VerifyTypedIds`, both methods empty, then
   `dotnet ef migrations remove`. If the tool is missing, ask before installing it (`dotnet tool install
   --local dotnet-ef` creates a tool manifest in the repo).
2. In a test: `SchemaDiffCheck.CompareWithSnapshot(dbContext)` must return 0 operations. It loads the
   migrations snapshot and runs `IMigrationsModelDiffer`. Measured: 0 for the converted model, 1
   `AlterColumn` once `HaveMaxLength` was removed, so the check is not vacuous.
3. No migrations (EnsureCreated, DB-first): compare against a copy of the old `DbContext` with
   `SchemaDiffCheck.Compare(before, after)`, or script the schema before and after and diff the SQL.
