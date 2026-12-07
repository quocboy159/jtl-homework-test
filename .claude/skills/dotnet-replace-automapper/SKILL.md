---
name: dotnet-replace-automapper
description: >
  Replace AutoMapper with manual mapping extension methods (ToResponse, ToEntity in a per-feature
  Mapping.cs) or, on request, Riok.Mapperly: inventory Profile, CreateMap, ForMember, ReverseMap,
  IValueResolver, IMapper.Map and ProjectTo calls, turn ProjectTo<T>() into an EF Core Select with an
  Expression<Func<T, TResult>> that still runs in SQL, keep nested, flattened and null results identical,
  replace ReverseMap with entity methods, remove the package last.
  USE FOR: "remove AutoMapper", "replace AutoMapper with manual mapping", "AutoMapper is commercial now",
  "AutoMapper vulnerability", "get rid of IMapper", "convert ProjectTo to Select", "AutoMapper to
  Mapperly", "Mapster vs Mapperly".
  DO NOT USE FOR: removing MediatR (dotnet-remove-mediatr), controllers to Minimal APIs
  (dotnet-controllers-to-minimal-apis), EF Core query performance (dotnet-efcore-performance-review),
  writing tests (dotnet-write-unit-tests), or new endpoints (dotnet-add-feature).
---

# Replace AutoMapper with Manual Mapping

Examples compile on .NET 10 (SDK 10.0.401, warnings as errors) in a scratch solution: an AutoMapper 14.0.0
"before", a manual "after", a Mapperly 4.3.1 version, and 3 passing xUnit parity tests on EF Core 10.0.15
with SQLite. Old and new returned the same JSON and the same SQL text. Results marked "measured" come from
that lab; they were the same on .NET 11 SDK with EF Core 11.0.0.

## Check first

1. Read `AGENTS.md` / `CLAUDE.md`. Find one existing manual mapping, if any, and copy its naming
   (`ToResponse()` vs `MapToResponse()`), file placement and visibility. Never invent a second convention.
2. Target: manual extension methods by default. Mapperly only when the user asks for a generator
   (`references/mapperly.md`). Mapster or a paid AutoMapper license only when the user picks it
   (`references/choosing-and-licensing.md`).
3. Run the inventory (`references/inventory-and-rollout.md`) and write the table: Profiles, `CreateMap`
   count, `ForMember` / `ReverseMap` / resolvers / converters, every `ProjectTo`, every `Map<>` and
   `Map(src, dest)`, `AddAutoMapper`, `AssertConfigurationIsValid` tests.
4. For each `ProjectTo`, note whether the query filters, sorts or pages after it. Those need care.
5. If the repo matches the free modular monolith layout, read `references/templates.md`.

## Target shape

```csharp
internal static class ShipmentMappings
{
    public static ShipmentResponse ToResponse(this Shipment shipment)
        => new(
            shipment.Number,
            shipment.OrderId,
            shipment.Address.ToResponse(),
            shipment.Carrier,
            shipment.ReceiverEmail,
            shipment.Status.ToString(),
            shipment.Items.Select(i => i.ToResponse()).ToList());

    public static AddressResponse ToResponse(this Address address) => new(address.Street, address.City, address.Zip);
}
```

Rules:
- Static extension methods, `internal static class`, next to the feature: `Features/<Feature>/<Feature>.Mapping.cs`
  when the feature has 2+ mappings, inline in the handler for a single short one, `Features/Shared/` for
  responses several features return.
- Positional records or `required` members on DTOs, so a new property is a compile error until mapped.
  This replaces `AssertConfigurationIsValid`.
- One method per source/target pair. No generic `Map<T>(object)`, no `IMapper`-like wrapper interface, no
  mapping service in DI.
- Services a resolver used become method parameters (`ToResponse(this Shipment s, Uri trackingBaseUrl)`).
- Full table of AutoMapper features and their manual form: `references/automapper-to-manual.md`.

## ProjectTo becomes Select

```csharp
// before
.ProjectTo<ShipmentSummaryResponse>(mapper.ConfigurationProvider)

// after
internal static readonly Expression<Func<Shipment, ShipmentSummaryResponse>> ToSummary = s => new ShipmentSummaryResponse(
    s.Number, s.Address.City, s.Status.ToString(), s.Items.Count, s.Items.Sum(i => i.Quantity));

context.Shipments.Where(s => s.Address.City == city).OrderBy(s => s.Number).Select(ShipmentProjections.ToSummary)
```

Rules:
- The projection must be an expression EF Core can translate: an `Expression<Func<>>` field or an inline
  `Select` with `new Dto(...)`, member access, navigations, `Count`/`Sum`/`Any`, nested `Select(...).ToList()`.
- Never `.Select(s => s.ToResponse())`. It compiles, runs, reads every column, and returned 0 of 2 items
  because `Items` was not loaded (measured).
- Never `ToListAsync()` then map in memory where `ProjectTo` used to be. It loads whole rows plus `Include`s.
- `Where`, `OrderBy`, `Skip`, `Take` on entity members before `Select`.
- Check with `query.ToQueryString()`: the SELECT list should be the DTO's columns.
- Details, measured failures and `AsSplitQuery`: `references/projections.md`.

## Requests to entities (ReverseMap and Map(src, dest))

```csharp
var shipment = Shipment.Create(number, request.OrderId, request.Address.ToAddress(), request.Carrier,
    request.ReceiverEmail, request.Items.Select(i => (i.Product, i.Quantity)), timeProvider.GetUtcNow().UtcDateTime);

var changed = shipment.TryChangeAddress(request.Address.ToAddress(), now);   // instead of mapper.Map(request, shipment)
```

Rules:
- Don't port `ReverseMap()` as a reverse extension method. Create through a factory or constructor;
  update through entity methods or explicit assignments of the fields the request may change.
- Server-owned fields (`Id`, `Number`, `Status`, `CreatedAt`, owner ids) are set by the server in one
  visible place, never copied from a request.
- If the repo's entities are anemic (public setters, no methods), a `ToShipment(this CreateShipmentRequest r,
  string number)` mapping is fine. Keep it, just make the server-owned values explicit parameters.

## Migrate one feature at a time

1. Add the mapping methods for one feature. Leave the profile in place.
2. Switch that feature's call sites; drop `IMapper` from its constructor. Build.
3. Run its tests. Optional safety net while both exist: compare old and new JSON
   (`examples/ShipmentMappingParityTests.cs`). For a real test suite, use dotnet-write-unit-tests.
4. Delete the `CreateMap` lines nothing else uses. Build. Next feature.
5. Order: in-memory `Map<>` first, then `ProjectTo` queries, then create/update flows, then resolvers.

## Remove AutoMapper last

Delete profiles, resolvers and converters, `AddAutoMapper(...)`, license key settings, configuration
validation tests and parity tests, then the `PackageReference` (and `PackageVersion` in
`Directory.Packages.props`). Build the solution and rerun the inventory greps: all empty, and
`dotnet list package --include-transitive` shows no AutoMapper. Checklist: `references/inventory-and-rollout.md`.

## License facts (say them factually, don't sell)

AutoMapper 15.0.0 (2025-07-02) and later are dual licensed: RPL-1.5 or a Lucky Penny Software commercial
license (free Community tier under 5M USD revenue). 14.0.0 is the last MIT version, but it has three open
high severity DoS advisories fixed only in 15.1.4 / 16.3.0+. Mapperly is Apache-2.0, Mapster is MIT.
Dates, versions and the comparison table (manual, Mapperly, Mapster, staying on 14.0.0):
`references/choosing-and-licensing.md`.

## Gotchas Claude gets wrong

1. **Replaces `ProjectTo` with `.Select(x => x.ToResponse())`.** EF Core evaluates the method on the client,
   selects all columns, and leaves unloaded navigations empty. No exception, wrong data.
2. **Uses `?.` inside the projection.** Expression trees reject it (CS8072). Write `s.Address.City`; EF Core
   returns null in SQL when `Address` is null. Use `?.` only in in-memory methods.
3. **Sorts after the projection into a positional record.** `.Select(ctor).OrderBy(d => d.ItemsCount)` throws
   "could not be translated" (measured). It worked with `ProjectTo` into a class with setters, so the
   migration breaks grid sorting. Sort on entity members first, or use a member-init DTO.
4. **Calls a helper inside a projection** (`s.Items.Select(i => i.ToResponse())`, `ToItem.Compile()(i)`).
   In the final `Select` EF Core quietly runs it on the client and reads every item column (measured); in
   `Where` or `OrderBy` it throws. Inline the inner `new ShipmentItemResponse(...)`.
5. **Assumes AutoMapper's null behavior is gone.** `Map` returned null for a null source, an empty list for a
   null collection, and null for `AddressCity` through a null `Address` (all measured). The manual method
   throws `NullReferenceException` in each case. Decide each case explicitly; most should fail fast.
6. **Ports `ReverseMap` literally.** `request -> entity` copies everything the names match, including
   ids and status. Use a factory or entity methods.
7. **Treats every `CreateMap` as live behavior.** Some maps are broken or unused: `ForMember` on a positional
   record's constructor member fails `AssertConfigurationIsValid` ("No available constructor") and `ProjectTo`
   throws "does not have a default constructor" (measured on 14.0.0). Port what the call sites use and what
   the tests prove, not the profile line by line.
8. **Leaves `Include` in front of a new `Select`.** It is ignored for projections (measured: same SQL). Remove
   it so readers don't think it matters.
9. **Writes a "mapping service" with `IMapper`-style DI** to keep constructor signatures. That rebuilds
   AutoMapper without the safety. Static methods, no DI.
10. **Moves enum to string mapping into SQL without checking.** `Status.ToString()` became
    `CAST("s"."Status" AS TEXT)` for a string-converted column (measured). For int-stored enums, check
    `ToQueryString()` on your provider.
11. **Removes the package first.** Hundreds of errors at once, and no parity check possible. Package last.
12. **Deletes `AssertConfigurationIsValid` without a replacement.** The replacement is the compiler:
    positional records or `required` members on DTOs. Without them a new DTO property silently stays default.
13. **Forgets license keys and DI leftovers.** `AUTOMAPPER_LICENSE_KEY` in deployment config, `cfg.LicenseKey`,
    `AutoMapper.Extensions.Microsoft.DependencyInjection` (deprecated since AutoMapper 13 merged it).
14. **Claims staying on 14.0.0 is free and safe.** Free yes (MIT); NU1903 reports three high severity
    advisories with no 14.x fix (measured on restore).
15. **Adds Mapperly without `RequiredMappingStrategy.Target`** and silences the RMG020 warnings by hand, or
    without `ExcludeAssets="runtime" PrivateAssets="all"`, shipping an assembly the app doesn't need.

## Files

| File | Covers |
|---|---|
| `references/automapper-to-manual.md` | Every Profile option and call site with its manual form, nulls, enums |
| `references/projections.md` | ProjectTo to Select, measured SQL and failures, compiled expressions, split queries |
| `references/inventory-and-rollout.md` | Grep inventory, rollout order, removal checklist, final report |
| `references/choosing-and-licensing.md` | AutoMapper license and advisories with dates, comparison table |
| `references/mapperly.md` | Mapperly setup, projections, diagnostics, limits |
| `references/templates.md` | Where mappings live in the free modular monolith template |
| `examples/Before.ShipmentProfile.cs`, `examples/Before.ShipmentQueries.cs` | AutoMapper 14 profile, ProjectTo and Map call sites |
| `examples/ShipmentMappings.cs`, `examples/ShipmentProjections.cs`, `examples/ShipmentQueries.cs` | Manual mapping, expression projections, handlers |
| `examples/Shipment.cs`, `examples/ShipmentContracts.cs` | Entity with factory and update method, response and request records |
| `examples/ShipmentMapper.Mapperly.cs` | Mapperly mapper with two queryable projections |
| `examples/ShipmentMappingParityTests.cs` | Temporary xUnit v3 tests comparing old and new JSON |
