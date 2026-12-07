# Value objects for primitive obsession

Code: `examples/ShipmentNumber.cs`, `examples/Address.cs`, `examples/ShipmentNumberConverter.cs`,
`examples/ShipmentEndpoints.cs` (Create). ErrorOr 2.1.1 in the examples; use the repo's own result type.

## Which primitives to wrap

Wrap a primitive when it has rules or gets confused with a sibling of the same type:
shipment number vs order number (both `string`), email vs phone, money (amount + currency), address,
weight with a unit. Leave plain: names and descriptions with no rule, flags, counters, timestamps.
Two value objects per aggregate in the first pass is plenty.

## Single-field value object

```csharp
public readonly record struct ShipmentNumber
{
    public const int MaxLength = 20;
    public string Value { get; }
    private ShipmentNumber(string value) => Value = value;

    public static ErrorOr<ShipmentNumber> Create(string? value) { /* trim, upper-case, length, charset */ }
    public static ShipmentNumber FromDatabase(string value) => new(value);
    public override string ToString() => Value;
}
```

Rules:
- Private constructor, public `Create` returning the result type. Error codes like
  `ShipmentNumber.TooLong` so the API maps them to a ValidationProblem key.
- Normalize inside `Create` (trim, casing). Equality then works on the normalized value.
- `FromDatabase` skips validation. Only the EF converter and trusted mappers call it.
- `default(ShipmentNumber).Value` is `null` even though the property is non-nullable. Entities get the
  value from `Create`; a `default` only appears through bugs.
- FluentValidation on the request can stay for messages and early exit; the value object is the last
  guard. Don't duplicate rules in both: call the factory from the validator or keep the validator
  to shape checks (required, max length) only.

## Collecting errors in the endpoint or handler

```csharp
var number = ShipmentNumber.Create(request.Number);
var address = Address.Create(request.Address.Street, request.Address.City, request.Address.Zip);

List<Error> errors = [.. number.ErrorsOrEmptyList, .. address.ErrorsOrEmptyList];
if (errors.Count > 0)
{
    return Results.ValidationProblem(errors.GroupBy(e => e.Code)
        .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
}
```

Measured: one bad request returned 400 with `ShipmentNumber.Invalid`, `Address.Street` and
`Address.Zip` in one body. In a repo with an existing `ToProblem()` helper, use it instead.

## Multi-field value object as a complex type

```csharp
public sealed record Address
{
    public string Street { get; private init; } = null!;
    public string City { get; private init; } = null!;
    public string Zip { get; private init; } = null!;
    private Address() { }
    public static ErrorOr<Address> Create(string? street, string? city, string? zip) { ... }
}
```

EF Core 10 complex type facts (Microsoft Learn "What's new in EF Core 10", checked 2026-11-30):
- `ComplexProperty(x => x.Address)` maps to columns in the owner table (`Address_Street`, ...); since EF 8.
- Optional complex types (`Address?`) are new in EF 10 and need at least one required property.
- `ComplexProperty(x => x.Address, b => b.ToJson())` maps to one JSON column (new in EF 10). JSON
  mapping also allows collections inside the type.
- Struct complex types are supported; collections of structs are not.
- Complex types have value semantics: assigning one address to two properties works, comparing them in
  LINQ compares contents, and `ExecuteUpdateAsync` can set their members. Owned types fail on all three.
- Microsoft advises moving owned types used for value objects to complex types.

Converter or complex type:

| Value object | Mapping |
|---|---|
| One field (`ShipmentNumber`, `Email`) | Value converter, same column as before |
| Several fields, queried by member (`Address.City`) | `ComplexProperty` (table splitting) |
| Several fields, read as a whole, or nested lists | `ComplexProperty(..., b => b.ToJson())` |
| Needs identity or its own table | Not a value object: an entity |
