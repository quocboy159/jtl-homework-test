# AutoMapper feature to manual code

One row per AutoMapper feature you will meet in a Profile or at a call site. Translate what the
configuration does at runtime, not what it looks like. When a row says "measured", it was checked
against AutoMapper 14.0.0 in the scratch lab described in SKILL.md.

## Profile configuration

| AutoMapper | Manual replacement |
|---|---|
| `CreateMap<Shipment, ShipmentResponse>()` with no options | One extension method that lists every target member: `public static ShipmentResponse ToResponse(this Shipment s) => new(s.Number, ...)` |
| Convention match by name (`Number` -> `Number`) | Write the assignment. The compiler checks it once the target uses positional records or `required` members |
| Flattening (`AddressCity` <- `Address.City`, `ItemsCount` <- `Items.Count`) | `s.Address.City`, `s.Items.Count`. In memory, decide the null case (see "Nulls" below) |
| `ForMember(d => d.X, o => o.MapFrom(s => expr))` | Put `expr` in the assignment for `X` |
| `ForCtorParam("x", o => o.MapFrom(...))` | The matching constructor argument |
| `ForMember(d => d.X, o => o.Ignore())` | Don't set it. If `X` is `required` or a constructor parameter, the DTO doesn't need `X`: remove it, or set it from where the real value comes from |
| `ForMember(..., o => o.NullSubstitute("n/a"))` | `s.Carrier ?? "n/a"` |
| `ForMember(..., o => o.Condition(s => s.X != null))` | `if (request.X is not null) { entity.X = request.X; }` in the handler or the entity method |
| `ForPath(d => d.Address.City, ...)` | Build the nested object explicitly |
| `ReverseMap()` | Never a reverse extension method by default. Requests become entities through a factory or entity method (SKILL.md, "Requests to entities") |
| `ConvertUsing(s => ...)` / `ITypeConverter<TSource, TDest>` | A `static` method (`ToShipmentStatus(this string value)`), called from the mappings that need it |
| `IValueResolver<TSource, TDest, TMember>` with injected services | A parameter on the mapping method: `ToResponse(this Shipment s, Uri trackingBaseUrl)`. The handler resolves the service and passes the value. Never call a service locator inside a mapping |
| `IMemberValueResolver` / `MapFrom<TResolver>()` | Same as above |
| `BeforeMap` / `AfterMap` | Plain code in the handler, before or after the call to the mapping method |
| `Include<TDerived, TDerivedDto>()` / `IncludeBase` | One method per derived type plus a `switch` on the source type in the base method |
| `ConstructUsing(...)` | The constructor call in the mapping method |
| `MaxDepth(n)` / `PreserveReferences()` | Don't map cycles. Response DTOs should be trees (`ShipmentItemResponse` has no `Shipment` back reference) |
| `AllowNullCollections = false` (the default) | AutoMapper turns a null source collection into an empty list (measured). Reproduce with `(s.Items ?? []).Select(...)` only if nulls can really occur in memory |
| `AddGlobalIgnore`, naming conventions (`LowerUnderscoreNamingConvention`) | Gone. Write the names you mean |
| Value transformers (`AddTransform<string>(s => s.Trim())`) | Apply the transform in the methods that need it, or normalize at the boundary (validator or entity method) |

## Call sites

| AutoMapper | Manual replacement |
|---|---|
| `mapper.Map<ShipmentResponse>(shipment)` | `shipment.ToResponse()` |
| `mapper.Map<List<ShipmentResponse>>(shipments)` | `shipments.Select(s => s.ToResponse()).ToList()` |
| `mapper.Map<ShipmentResponse>(null)` returns null (measured) | `shipment?.ToResponse()`, or handle not found before mapping (usually the better fix) |
| `mapper.Map(request, shipment)` (update in place) | Entity method (`shipment.TryChangeAddress(...)`) or explicit assignments of the allowed fields |
| `mapper.Map<Shipment>(request)` | `Shipment.Create(...)` or a `ToShipment(this CreateShipmentRequest r, string number)` method that also sets server-owned fields |
| `query.ProjectTo<ShipmentResponse>(mapper.ConfigurationProvider)` | `query.Select(ShipmentProjections.ToResponse)` (`references/projections.md`) |
| `ProjectTo<T>(config, new { userId })` (parameterized projection) | A method that returns the expression and closes over the value: `static Expression<Func<Shipment, ShipmentResponse>> ToResponse(Guid userId) => s => ...` |
| `ProjectTo<T>(config, null, d => d.Items)` (explicit expansion) | A second projection that includes `Items`; the default one leaves them out |
| `mapper.ConfigurationProvider.AssertConfigurationIsValid()` in a test | Delete the test with the profiles. The compiler now does that job (`required`, positional records) |
| `IMapper` injected into a constructor | Remove the parameter. Mapping methods are static |

## Nulls

| Case | AutoMapper did | Manual code |
|---|---|---|
| Source object null in `Map` | returned null | Check before mapping; `?.ToResponse()` only when null is a valid answer |
| Flattened member through a null navigation (`Address.City` when `Address` is null), in memory | returned null (measured) | `s.Address?.City` in memory; in an `Expression` write `s.Address.City`, EF Core propagates the null in SQL |
| Null source collection, in memory | empty list (measured) | `(s.Items ?? []).Select(...)`, only if the property can be null |
| Nullable to non-nullable (`int?` -> `int`) | default value | Make the choice visible: `s.Weight ?? 0` or keep the target nullable |

Expression trees reject `?.` with CS8072 (measured on C# 14). Inside `Expression<Func<>>` use
`s.Address == null ? null : s.Address.City` if you need it to work in memory too.

## Enums

AutoMapper maps enum to string by name and parses strings into enums by name. Manual:
`s.Status.ToString()` in both `ToResponse` and the projection. In the lab (column stored as string with
`HasConversion<string>()`) EF Core translated it to `CAST("s"."Status" AS TEXT)`. For an enum stored as int,
check the SQL with `ToQueryString()` on your provider before you trust it. For string to enum, parse in the
validator, not in the mapping, so a bad value becomes a 400 and not an exception.
