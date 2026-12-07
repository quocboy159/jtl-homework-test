# Inventory, rollout and removal

## Inventory commands

Run from the repository root. `grep` works everywhere; swap in `rg` if you have it.

```bash
# Packages (direct and central package management)
grep -rniE 'AutoMapper' --include='*.csproj' --include='Directory.Packages.props' --include='*.props' .
dotnet list package --include-transitive | grep -i automapper

# Configuration
grep -rnE 'class \w+ *: *Profile\b' --include='*.cs' .
grep -rnE 'CreateMap<' --include='*.cs' . | wc -l
grep -rnE 'ForMember|ForCtorParam|ForPath|ReverseMap|ConvertUsing|ConstructUsing|BeforeMap|AfterMap|Include<|IncludeBase|MaxDepth|PreserveReferences|NullSubstitute|Condition\(' --include='*.cs' .
grep -rnE 'IValueResolver|IMemberValueResolver|ITypeConverter|IValueConverter|IMappingAction' --include='*.cs' .

# Registration
grep -rnE 'AddAutoMapper|new MapperConfiguration|Mapper\.Initialize|LicenseKey' --include='*.cs' .

# Call sites
grep -rnE 'ProjectTo<|ProjectTo\(' --include='*.cs' .
grep -rnE '\.Map<|\.Map\(' --include='*.cs' . | grep -v 'app\.Map\|MapGet\|MapPost\|MapPut\|MapDelete\|MapGroup'
grep -rnE 'IMapper\b' --include='*.cs' . | grep -v '^.*using '

# Tests
grep -rnE 'AssertConfigurationIsValid|CompileMappings' --include='*.cs' .
```

Write the result down as a table before changing code:

| Feature folder or class | ProjectTo | Map<> | Map(src, dest) | Resolvers / converters | Notes |
|---|---|---|---|---|---|
| Shipments/GetShipments | 1 | 0 | 0 | 0 | sorts after ProjectTo by column name |
| Shipments/CreateShipment | 0 | 2 | 0 | 0 | `Map<Shipment>(request)` |
| Shipments/UpdateAddress | 0 | 0 | 1 | 0 | update in place: needs an entity method |

Rules:
- `ProjectTo` rows are the risky ones. Note for each whether the code filters, sorts or pages after it.
- `Map(src, dest)` rows are updates. They become entity methods or explicit assignments, never a generic
  "copy everything" method.
- A resolver or converter that injects services means a mapping method parameter. Note which service.
- Profiles in a shared "Mappings" folder often serve several features. Map each `CreateMap` to the call
  sites that use it before deleting anything.
- Note the AutoMapper version. 15.0.0 and later are dual licensed (RPL-1.5 or commercial), and current
  versions log a warning when no license key is set. Versions before 15.1.4, and 16.x before 16.3.0, have
  open high severity advisories. See `references/choosing-and-licensing.md`.

## Rollout order

1. Add the mapping methods for one feature next to it (`Features/<Feature>/<Feature>.Mapping.cs`, or the
   shared folder for responses several features return). Don't touch the profile yet.
2. Switch that feature's call sites: `ProjectTo` to `Select`, `Map<>` to the extension method, updates
   to entity methods. Remove `IMapper` from its constructor.
3. Build. Run the feature's tests, plus the optional parity test (`examples/ShipmentMappingParityTests.cs`)
   while the profile still exists.
4. Delete the `CreateMap` lines no other call site uses. Build again.
5. Commit per feature or per small group, if the user wants commits. Repeat.
6. When no `IMapper`, `ProjectTo` or `CreateMap` is left, remove AutoMapper (below).

Order the features: read-only `Map<>` first (easy, builds confidence), then `ProjectTo` queries (need SQL
checks), then create/update flows (need entity methods), then anything with resolvers.

If two features share one DTO and one `CreateMap`, migrate them together or keep the shared mapping method
in `Features/Shared/` from the start.

## Removing AutoMapper

1. Delete every `Profile` class and custom resolver/converter class.
2. Delete `services.AddAutoMapper(...)`, any `MapperConfiguration` singleton, and license key settings
   (`cfg.LicenseKey`, `AUTOMAPPER_LICENSE_KEY` in config, CI secrets, deployment manifests).
3. Delete tests that call `AssertConfigurationIsValid` or construct a `MapperConfiguration`, and the
   parity tests (they reference AutoMapper).
4. Remove the `PackageReference` from every project, and the `PackageVersion` from
   `Directory.Packages.props` if central package management is on. Also remove
   `AutoMapper.Extensions.Microsoft.DependencyInjection` and `AutoMapper.Collection*` if present.
5. `dotnet build` the whole solution, then run the inventory greps again: all must return nothing.
6. `dotnet list package --include-transitive | grep -i automapper` must be empty. A transitive reference
   means another package still pulls it in; report it.
7. Remove `using AutoMapper;` and `using AutoMapper.QueryableExtensions;` leftovers (the build warns on
   unused usings only if the repo enables IDE0005 in build).

## What to report at the end

- Features migrated, mapping files added, profiles and resolvers deleted.
- Each former `ProjectTo` and the check done on it (parity test, `ToQueryString`, or both).
- Behavior changes you kept on purpose (for example: null collection now throws instead of becoming empty,
  because nulls cannot happen there).
- Anything left: transitive AutoMapper, a resolver you couldn't translate, sorts after projection.
