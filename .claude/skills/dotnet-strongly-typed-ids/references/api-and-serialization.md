# Binding, JSON and OpenAPI

Measured in a net10.0 Minimal API with Microsoft.AspNetCore.OpenApi 10.0.15. Code:
`examples/ShipmentEndpoints.cs`, `examples/StronglyTypedIdJsonConverterFactory.cs`,
`examples/StronglyTypedIdSchemaTransformer.cs`.

## Where typed IDs go

| Place | Type | Why |
|---|---|---|
| Route, query, header parameters | `ShipmentId`, `CarrierId?` | Parsed once by `TryParse`; handler gets the right type |
| Request and response DTOs | `Guid`, `long`, `string` | Contract stays plain; no converter or schema work |
| Handler and domain method parameters | `ShipmentId` | This is where swapped IDs get caught |
| Integration events, PublicApi contracts | `Guid`, `string` | Other modules must not reference your Domain |
| Logs | `{ShipmentId}` | Works because `ToString()` is overridden |

If the team wants typed IDs in DTOs, register the JSON factory and the schema transformer below, and
say in the answer that the contract now depends on them.

## Binding

- Minimal APIs bind a type from route, query or header when it has
  `static bool TryParse(string?, IFormatProvider?, out T)` (what `IParsable<T>` gives) or
  `TryParse(string?, out T)`. Arrays from the query (`ShipmentId[] ids`) work too.
- Measured: `/api/shipments/not-a-guid` gives 400, an unknown valid Guid gives 404, `?carrierId=oops` gives 400.
- Without `TryParse`: analyzer ASP0020 warns, and at startup a GET endpoint throws "Body was inferred
  but the method does not allow inferred body parameters".
- `{id:guid}` route constraint: OpenAPI shows `format: uuid`, but a bad id no longer matches the route,
  so the client gets 404 instead of 400. Pick one behavior per API and keep it.
- MVC controllers bind `IParsable<T>` types from route and query too.
- Reject `Guid.Empty` in `TryParse` only if the API treats it as invalid input; otherwise a lookup with
  it simply returns 404.

## Links and Location headers

`Results.CreatedAtRoute("GetShipmentById", new { id = shipment.Id }, ...)` formats the route value with
`ToString()`. With the override the Location header is `/api/shipments/01a2...` (measured); with the
record default it would contain `ShipmentId { Value = ... }`.

## JSON

- Default System.Text.Json output for `ShipmentId` is `{"value":"..."}` (measured).
- `StronglyTypedIdJsonConverterFactory` writes the inner value: `"01a2..."` for Guid IDs, `42` for long IDs.
- `CanConvert` must return false for `Nullable<T>`; System.Text.Json wraps the converter for `CarrierId?`
  itself. Returning true threw `ArgumentException` (generic constraint violation) at serialization (measured).
- Implement `ReadAsPropertyName` / `WriteAsPropertyName` so `Dictionary<ShipmentId, T>` round-trips (measured).
- The factory uses `MakeGenericType`, which is not trimming or Native AOT safe. For AOT, put
  `[JsonConverter(typeof(StronglyTypedIdJsonConverter<ShipmentId, Guid>))]` on each ID instead.
- Register for HTTP with `ConfigureHttpJsonOptions` (Minimal APIs) or
  `AddControllers().AddJsonOptions(...)` (MVC). Messaging and caching serializers need their own registration.

## OpenAPI (Microsoft.AspNetCore.OpenApi)

| Without transformer | With `StronglyTypedIdSchemaTransformer` |
|---|---|
| `"ShipmentId": {}` (any value) | `"ShipmentId": {"type":"string","format":"uuid"}` |
| `"ShipmentItemId": {}` | `{"type":"integer","format":"int64"}` |
| Route `{id}`: `{"type":"string"}` | Same: parameters are not touched; use `{id:guid}` for `format: uuid` |

- Don't add `null` to the component schema for `Nullable<T>`: the property already gets
  `oneOf: [{type: null}, {$ref}]`, and the component is shared by every use (measured bug).
- Endpoints returning `IResult` only show the schema with `.Produces<T>()` or `TypedResults`.
- Swashbuckle instead: `options.MapType<ShipmentId>(...)` returning a string schema with format `uuid`.
  The `OpenApiSchema` API differs between Swashbuckle 6-9 (Microsoft.OpenApi 1.x, `Type = "string"`)
  and 10 (2.x, `Type = JsonSchemaType.String`); not compiled here. Full OpenAPI setup is the job of
  dotnet-add-openapi-docs.
