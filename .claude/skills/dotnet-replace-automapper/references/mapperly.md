# Mapperly (only when the user asks for a generator)

Riok.Mapperly 4.3.1 (Apache-2.0) generates plain C# mapping code at build time. No reflection, no runtime
configuration, no DI registration. `examples/ShipmentMapper.Mapperly.cs` compiles with warnings as errors on
net10.0 and returned the same JSON and the same SQL as AutoMapper `ProjectTo` in the lab.

## Setup

```xml
<PackageReference Include="Riok.Mapperly" Version="4.3.1" ExcludeAssets="runtime" PrivateAssets="all" />
```

`ExcludeAssets="runtime" PrivateAssets="all"` is what the Mapperly docs recommend: no Mapperly assembly ships
with the app (measured: none in `bin`). `dotnet add package` doesn't add these attributes; edit them in.
With central package management, the version goes to `Directory.Packages.props`.

```csharp
[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
internal static partial class ShipmentMapper
{
    public static partial ShipmentResponse ToResponse(this Shipment shipment);

    public static partial IQueryable<ShipmentResponse> ProjectToResponse(this IQueryable<Shipment> query);

    public static partial IQueryable<ShipmentSummaryResponse> ProjectToSummary(this IQueryable<Shipment> query);

    [MapPropertyFromSource(nameof(ShipmentSummaryResponse.TotalQuantity), Use = nameof(TotalQuantity))]
    private static partial ShipmentSummaryResponse ToSummary(Shipment shipment);

    private static int TotalQuantity(Shipment shipment) => shipment.Items.Sum(i => i.Quantity);
}
```

Rules:
- One mapper class per feature or per aggregate, `internal static partial`, next to the feature. Not one
  global mapper for the whole app.
- `RequiredMappingStrategy.Target`: every target member needs a source, but entity members that the DTO
  doesn't show (`Id`, `CreatedAt`) don't produce RMG020 warnings. Measured: without it, the example
  reported RMG020 six times (`Id`, `CreatedAt`, `UpdatedAt`, `ShipmentId`, ...); with it, the build is clean.
- An `IQueryable<TSource> -> IQueryable<TTarget>` partial method generates a `Queryable.Select` with an
  expression tree. The lab output was `x => new ShipmentSummaryResponse(x.Number, x.Address.City,
  (string)x.Status.ToString(), x.Items.Count, Enumerable.Sum(x.Items, i => i.Quantity))`.
- Custom values: `[MapPropertyFromSource(..., Use = nameof(Method))]` or `[MapProperty(...)]`. For a
  projection, the user method must be expression-bodied (or one local variable) and translatable. Mapperly
  inlined `TotalQuantity` into the projection in the lab. If it can't inline, it reports RMG068 (Info) and
  the projection may load more data.
- Flattening is automatic by name (`AddressCity` from `Address.City`, `ItemsCount` from `Items.Count`).
- Enum to string: in-memory mapping generates a `switch` with `nameof`; projections use `ToString()`.

## Make the diagnostics errors

```ini
# .editorconfig
[*.cs]
dotnet_diagnostic.RMG012.severity = error   # target member has no source
dotnet_diagnostic.RMG020.severity = error   # source member not mapped (skip with RequiredMappingStrategy.Target)
dotnet_diagnostic.RMG068.severity = warning # projection could not inline a user method
```

With `TreatWarningsAsErrors` already on, RMG012 is an error without this (measured: adding a `TrackingUrl`
target member with no source failed the build with RMG012 and RMG013).

## Projection limits (from the Mapperly docs)

- Object factories, reference handling and deep cloning are not applied in projections.
- Enum mappings with the `ByName` strategy are not supported in projections.
- Nullable reference type checks are off inside the generated projection (`#nullable disable`).
- Constructors with unmatched optional parameters are ignored.

## Mapperly and the rest of the skill

Everything else stays the same: requests become entities through entity methods (don't generate
`CreateShipmentRequest -> Shipment` maps), filter and sort before the projection, migrate one feature at a
time, remove AutoMapper last. Mapperly 5.0 is in prerelease on 2026-11-30; stay on 4.x unless the user
asks for 5.
