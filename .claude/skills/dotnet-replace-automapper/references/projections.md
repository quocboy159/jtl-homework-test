# ProjectTo to Select: keep the query in SQL

`ProjectTo<T>()` builds an expression tree from the profile and hands it to EF Core, so the database returns
only the DTO columns. The replacement must still be an expression tree. Everything below was measured with
EF Core 10.0.15 on SQLite in memory (the same output on EF Core 11.0.0).

## Two shapes

Reusable projection (used by 2+ queries, or long):

```csharp
internal static class ShipmentProjections
{
    public static readonly Expression<Func<Shipment, ShipmentSummaryResponse>> ToSummary = s => new ShipmentSummaryResponse(
        s.Number,
        s.Address.City,
        s.Status.ToString(),
        s.Items.Count,
        s.Items.Sum(i => i.Quantity));
}

var rows = await context.Shipments
    .Where(s => s.Address.City == city)
    .OrderBy(s => s.Number)
    .Select(ShipmentProjections.ToSummary)
    .ToListAsync(ct);
```

Inline `Select` (one query uses it): write the same `new ShipmentSummaryResponse(...)` inside `.Select(s => ...)`.

Both produce the same SQL as `ProjectTo` did (measured, character for character):

```sql
SELECT "s"."Number", "s"."Address_City", CAST("s"."Status" AS TEXT),
  (SELECT COUNT(*) FROM "ShipmentItem" AS "s0" WHERE "s"."Id" = "s0"."ShipmentId"),
  (SELECT COALESCE(SUM("s1"."Quantity"), 0) FROM "ShipmentItem" AS "s1" WHERE "s"."Id" = "s1"."ShipmentId")
FROM "Shipments" AS "s"
WHERE "s"."Address_City" = 'Kyiv'
```

## What goes wrong, measured

| Replacement | What happened |
|---|---|
| `.Select(s => s.ToResponse())` (in-memory method) | No error. SQL selects all 11 `Shipments` columns, no join. `Items` came back empty (0 of 2) because the method ran on an entity without its navigation loaded |
| Same plus `.Include(s => s.Items)` | Correct data, but every column of both tables plus a `LEFT JOIN` and `ORDER BY "s"."Id"`. This is "load the entity and map in memory", not a projection |
| `await query.Include(...).ToListAsync()` then `.Select(s => s.ToResponse())` | Same as above. Fine for a single entity you are about to change; a regression for list endpoints that used `ProjectTo` |
| `.Where(s => s.ToResponse().Items.Count > 1)` | Throws `InvalidOperationException: The LINQ expression ... could not be translated` |
| `.Select(ctorProjection).OrderBy(d => d.ItemsCount)` (positional record) | Throws "could not be translated". `ProjectTo` into the same positional record throws too |
| `.ProjectTo<ClassDto>().OrderBy(d => d.ItemsCount)` (class with setters) | Works: AutoMapper built `new ClassDto { ... }` |
| `.Select(s => new ClassDto { ... }).OrderBy(d => d.ItemsCount)` | Works |
| Nested `s.Items.Select(i => i.ToResponse())` inside a translatable `Select` | Works: EF Core loads the item rows and runs the method on the client for each item. All item columns are read |

Rules that follow:
- Filter, sort and page on entity members before `Select`. That keeps index use and works with any DTO shape.
- If the old code sorts or filters after `ProjectTo` (grid sorting by column name, OData, a dynamic
  `OrderBy(string)`), keep a member-init DTO (`new X { A = ..., B = ... }`) for that projection, or
  translate the sort key to the entity member before `Select`.
- Never call an extension method that takes the entity inside a top-level `Select`. If you want one
  definition for both SQL and memory, write the expression once and compile it:

```csharp
private static readonly Func<Shipment, ShipmentResponse> ToResponseCompiled = ShipmentProjections.ToResponse.Compile();
```

  The compiled delegate gave the same JSON as the SQL projection in the lab. It has no null safety in memory,
  and the entity must have its navigations loaded.

## Allowed inside the expression

- Member access through navigations and owned types (`s.Address.City`). EF Core turns a null navigation into
  a null column value; `?.` is a compile error (CS8072).
- `new Dto(...)` and `new Dto { ... }`, nested DTOs (`new AddressResponse(...)`), collection projections
  (`s.Items.Select(i => new ShipmentItemResponse(i.Product, i.Quantity)).ToList()`).
- Aggregates the provider translates: `Count`, `Sum`, `Max`, `Any`, `First...OrDefault` on navigations.
- `ToString()` on enums stored as strings, simple arithmetic, `??`, conditional `? :`.
- Captured variables (`userId`) from the enclosing method. They become SQL parameters.

Not allowed (throws, or silently switches to client evaluation in the last `Select`):
- Your own methods, `static` helpers, extension methods over the entity, custom formatting. Anything
  else you are unsure about: check with `ToQueryString()`.
- Invoking another `Expression<Func<>>` (`ToItem.Compile()(i)` inside the lambda). Inline the inner
  projection, or use LINQKit's `Expand` if the repo already uses it. Don't add LINQKit for this alone.

## Collections and query shape

- A DTO with 2+ collections from one row can multiply rows (cartesian explosion). `AsSplitQuery()` works
  with projections too (measured: 2 commands for `ToResponse`, same data). Keep an `OrderBy` before it
  so paging is stable.
- `ProjectTo` never needed `Include`. Neither does `Select`: remove `Include` calls that sat in front of the
  old `ProjectTo`. Measured: `Include(s => s.Items).Select(ToSummary)` produces the same SQL as without it.

## Verify

- `query.ToQueryString()` in a test or a debug session: the SELECT list should match the DTO, not the table.
- Compare JSON of old and new results while both exist (`examples/ShipmentMappingParityTests.cs`).
- Log SQL with `LogTo(Console.WriteLine, LogLevel.Information)` in development if the repo has no
  query logging.
