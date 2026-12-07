---
name: dotnet-strongly-typed-ids
description: >
  Introduce strongly typed IDs (readonly record struct ShipmentId(Guid Value) with New(), IParsable<T>,
  ToString) and validated value objects into an existing .NET 10 app, one entity at a time: EF Core
  ValueConverter and ConfigureConventions, keys and foreign keys, ValueGeneratedNever vs generated keys,
  Guid.CreateVersion7, query translation, a JsonConverterFactory, an OpenAPI schema transformer,
  ErrorOr factories instead of exceptions, EF Core 10 complex types, and an empty-migration check.
  USE FOR: "strongly typed ids", "typed ids", "replace Guid ids", "primitive obsession", "value
  objects", "StronglyTypedId vs Vogen", "value converter for ids", "id shows as object in Swagger".
  DO NOT USE FOR: a new entity or migration (dotnet-add-entity-and-migration), adding a result type
  (dotnet-result-pattern-errors), mapping libraries (dotnet-replace-automapper), full OpenAPI docs
  (dotnet-add-openapi-docs), EF Core 11 APIs (efcore-11), or general review (dotnet-clean-code-review).
---

# Strongly Typed IDs and Value Objects

All code in `examples/` compiles with `-warnaserror` in a scratch net10.0 app (SDK 10.0.401, EF Core
10.0.15, Microsoft.AspNetCore.OpenApi 10.0.15, ErrorOr 2.1.1). It was run over HTTP against SQLite; the
schema diff was checked on the SQLite, SQL Server and Npgsql (snake_case) providers. "Measured" means
seen in that run.

## Check first

1. Read `AGENTS.md` / `CLAUDE.md`. Find the ORM and provider, how IDs are created today
   (`Guid.NewGuid()` in a factory, database identity, or EF client-side generation), the result type
   (ErrorOr, FluentResults, an own `Result<T>`), and whether DTOs use `Guid` or domain types.
2. Search for existing typed IDs before adding any: `record struct \w+Id\(`, `[StronglyTypedId`,
   `[ValueObject`, `ValueConverter<`. Extend what exists; never add a second style.
3. Check that it pays off. Worth it: 3+ entities with the same key type, methods taking two or more
   IDs, IDs passed across layers and handlers, a rich domain. Not worth it: CRUD over a few tables,
   a generated client or DB-first code that rewrites entities, Dapper-only data access, a team that
   did not agree. Say so and stop if it does not pay off.
4. Pick ONE aggregate (for example Carrier, then Shipment). Finish it with a green build before the next.
5. Modular monolith template (Carriers, Shipments, Stocks): read `references/templates.md`.

## Step 1: the ID type

```csharp
public readonly record struct ShipmentId(Guid Value) : IStronglyTypedId<ShipmentId, Guid>, IParsable<ShipmentId>
{
    public static ShipmentId New() => new(Guid.CreateVersion7());
    public static ShipmentId Empty => default;
    public static ShipmentId From(Guid value) => new(value);
    public static ShipmentId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));
    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out ShipmentId result) { ... }
    public override string ToString() => Value.ToString();
}
```

Rules:
- `readonly record struct`: value equality, no allocation, `default` is `Empty`. Put it next to the
  entity in the Domain project.
- `IParsable<T>` makes it bindable from route, query and header in Minimal APIs and MVC.
- Override `ToString()`. The record default prints `ShipmentId { Value = ... }` (measured) into
  route links, logs and messages.
- `IStronglyTypedId<TSelf, TValue>` (`examples/IStronglyTypedId.cs`) is optional; it lets one
  generic EF converter and one JSON factory serve every ID.
- Database-generated keys wrap the provider type: `ShipmentItemId(long Value)`, no `New()`.

## Step 2: EF Core mapping

```csharp
protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
{
    configurationBuilder.Properties<ShipmentId>().HaveConversion<StronglyTypedIdValueConverter<ShipmentId, Guid>>();
    configurationBuilder.Properties<ShipmentNumber>().HaveConversion<ShipmentNumberConverter>()
        .HaveMaxLength(ShipmentNumber.MaxLength);
}
// OnModelCreating
entity.Property(x => x.Id).ValueGeneratedNever();          // Guid ids: the domain calls ShipmentId.New()
item.Property(x => x.Id).ValueGeneratedOnAdd();            // long ids: identity still works (EF Core 7+)
```

Rules:
- Register each type once in `ConfigureConventions`; it covers keys, foreign keys and nullable
  `CarrierId?` properties (measured). Per-property `HasConversion` is only for one-off columns.
  Scanning the domain assembly is in `examples/StronglyTypedIdConventions.cs`.
- Keep the column type: the converter goes to `Guid`/`long`/`string`, and `HasMaxLength`/`HaveMaxLength`
  moves with it.
- Keys and FKs need nothing else: `HasForeignKey(x => x.CarrierId)` works with `CarrierId` on both sides.
- Details, provider table and query rules: `references/ef-core-mapping.md`.

## Step 3: migrate one aggregate in this order

1. Add the ID type. 2. Add or reuse the converter registration. 3. Change the entity (`Id`, FKs that
point to it, factory uses `ShipmentId.New()`). 4. Configuration (`ValueGeneratedNever`, remove
leftovers). 5. Handlers: `Guid id` parameters become `ShipmentId`, queries compare typed values.
6. Endpoints: route and query parameters can take `ShipmentId` directly; DTOs keep `Guid`.
7. `dotnet build -warnaserror` green, run the tests, then the schema check (Step 6). Then the next aggregate.

```csharp
app.MapGet("/api/shipments/{id}", GetById);                  // bad id -> 400, unknown id -> 404 (measured)
private static async Task<IResult> GetById(ShipmentId id, ShippingDbContext dbContext, CancellationToken ct)
{
    var shipment = await dbContext.Shipments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
    return shipment is null ? Results.NotFound() : Results.Ok(shipment.ToResponse());   // Id = shipment.Id.Value
}
```

## Step 4: JSON and OpenAPI, only when typed IDs leave the domain

Default: request and response DTOs use `Guid`/`long`/`string`, mapped at the edge. If typed IDs do
appear in DTOs, events or cached payloads, register both:

`ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new StronglyTypedIdJsonConverterFactory()))`
and `AddOpenApi(o => o.AddSchemaTransformer<StronglyTypedIdSchemaTransformer>())`. Without the converter the JSON is `{"value":"..."}`; without the transformer the OpenAPI schema is `{}`
(both measured). Route parameters show as `"type":"string"`; add `{id:guid}` for `format: uuid`, which
also turns a bad id into 404 instead of 400. `references/api-and-serialization.md`.

## Step 5: value objects with validation

```csharp
public static ErrorOr<ShipmentNumber> Create(string? value) { /* trim, length, charset -> Error.Validation */ }
public static ShipmentNumber FromDatabase(string value) => new(value);   // converter only, no validation
```

Rules:
- The factory returns the repo's result type (ErrorOr here) and never throws for bad input. Collect
  errors from several factories and return one ValidationProblem.
- The EF converter calls `FromDatabase`, never `Create(...).Value`: one legacy row would break the query.
- Multi-field value objects (`Address`) map with `ComplexProperty`, not a converter. EF Core 10 adds
  optional (`Address?`), struct and JSON (`ToJson()`) complex types. `references/value-objects.md`.

## Step 6: prove the schema did not change

Same provider column type means no migration. Prove it: `dotnet ef migrations add VerifyTypedIds`
(with the repo's `--project`, `--startup-project`, `--context`), check that `Up()` and `Down()` are empty,
then `dotnet ef migrations remove`.

No `dotnet-ef` tool or no migrations: `examples/SchemaDiffCheck.cs` runs EF's model differ against the
snapshot (or an old context) in a test. Measured: 0 operations on SQL Server and Npgsql; SQLite showed one
`AlterColumn` until `UseAutoincrement()` was added to the converted `long` key.

## Cross-module contracts

Rule: typed IDs never cross a module boundary. `PublicApi` contracts, integration events and messages
use `Guid`/`string`. The calling module wraps them at its edge (`new CarrierId(request.CarrierId)`). A
module that stores another module's ID either keeps the primitive or defines its own local type. A
shared-kernel ID project is a team decision; it couples every module's release to it.

## Library or hand-written, and .NET 11

Default to hand-written record structs (about 20 lines per ID). StronglyTypedId (MIT) is still
1.0.0-beta08 from April 2024; Vogen (Apache-2.0, 8.0.7) fits many validated value objects and bans
`new`/`default` with analyzers. Don't add a library to a repo that already has hand-written IDs.
Comparison: `references/libraries.md`. EF Core 11 adds keys on a scalar nested in a complex type
(`HasKey(c => c.CustomerId.Value)`) and strips no-op `CAST`s on converted columns; converters still work.

## Gotchas Claude gets wrong

1. **`x.Id.Value == guid` in a LINQ query.** EF can't translate members of converted properties (measured
   `InvalidOperationException`). Compare typed values: `x.Id == id`, `ids.Contains(x.Id)`.
2. **Typed parameters in `FromSql`.** Throws "doesn't have a store type mapping for properties of type
   'ShipmentId'" (measured). Pass `id.Value`.
3. **Leaves Guid keys on EF value generation.** A converted Guid key gets `ValueGenerated.Never`; a forgotten
   assignment silently inserts `Guid.Empty` (measured). Assign `ShipmentId.New()` in the factory and say
   `ValueGeneratedNever()` explicitly. The provider's sequential/v7 generator no longer runs.
4. **`Guid.CreateVersion7()` on SQL Server as "sequential".** Measured: v7 order holds for .NET and
   PostgreSQL byte order, not for `SqlGuid` order. On SQL Server it is unique, not insert-ordered.
5. **Generic converter calls `TId.From(value)` inside the lambda.** CS8927: expression trees can't access
   static abstract members. Call a private static helper (`examples/StronglyTypedIdValueConverter.cs`).
6. **JSON factory claims `Nullable<T>`.** `CanConvert` returning true for `CarrierId?` throws
   `ArgumentException` (measured). Return false; System.Text.Json wraps nullable itself.
7. **No `ReadAsPropertyName` / `WriteAsPropertyName`.** `Dictionary<ShipmentId, T>` throws
   `NotSupportedException` "not a supported dictionary key" (measured).
8. **OpenAPI transformer marks the shared schema nullable.** The `Nullable<T>` property already gets
   `oneOf: [null, $ref]`; adding `Null` to the component makes every use nullable.
9. **No `TryParse`.** A `ShipmentId` route parameter on GET fails at startup with "Body was inferred but the
   method does not allow inferred body parameters" (measured); analyzer ASP0020 warns first.
10. **Converter drops the max length.** Without `HaveMaxLength` the diff showed `nvarchar(20)` to `nvarchar(450)`
    (SQL Server) and `varchar(20)` to `text` (Npgsql), measured.
11. **Converter validates on read.** `Create(v).Value` or a throwing constructor in the converter fails every
    query that touches one bad legacy row. Read through `FromDatabase`.
12. **Throws from value object constructors** for user input. Return the repo's result type; keep
    `ArgumentException` only for programmer errors.
13. **Typed IDs in PublicApi contracts or integration events.** Other modules then reference your Domain.
14. **`new ShipmentId()` compiles.** It is `Empty`. Guard in factories and handlers; Vogen's analyzer is the
    only compile-time ban.
15. **Converts every entity at once.** One aggregate per step with a green build; FKs pointing at it change in
    the same step.
16. **Owned types for value objects.** Use `ComplexProperty`: value semantics, `ExecuteUpdate` support.
    Moving `OwnsOne` to `ComplexProperty` kept the same columns (measured 0 operations).
17. **Optional complex type with only nullable members.** EF Core 10 needs at least one required property.
18. **Keeps `Guid` in handler signatures** "for convenience". The type safety lives in handler and
    domain method parameters; convert in the endpoint, not deeper.

## Files

| File | Covers |
|---|---|
| `references/ef-core-mapping.md` | Converters, conventions, keys, value generation per provider, query rules |
| `references/api-and-serialization.md` | Binding, DTO rule, JSON factory, OpenAPI transformer, route constraints |
| `references/value-objects.md` | Result factories, `FromDatabase`, complex types (table split, optional, JSON) |
| `references/libraries.md` | StronglyTypedId and Vogen compared with hand-written |
| `references/templates.md` | Recipe for the free modular monolith template |
| `examples/IStronglyTypedId.cs`, `ShipmentId.cs`, `ShipmentItemId.cs`, `ShipmentNumber.cs`, `Address.cs`, `Shipment.cs` | IDs (Guid v7, database-generated), value objects with ErrorOr factories, entity |
| `examples/StronglyTypedIdValueConverter.cs`, `StronglyTypedIdConventions.cs`, `ShipmentNumberConverter.cs`, `ShippingDbContext.cs` | EF Core mapping |
| `examples/SchemaDiffCheck.cs` | Model differ against the snapshot or an old context |
| `examples/StronglyTypedIdJsonConverterFactory.cs`, `StronglyTypedIdSchemaTransformer.cs`, `ShipmentEndpoints.cs` | JSON, OpenAPI, endpoints |
