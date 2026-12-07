---
name: aspnetcore-11
description: >
  Write ASP.NET Core 11 (.NET 11) Minimal API and MVC code with the new framework features:
  async validation (AsyncValidationAttribute, IAsyncValidatableObject), built-in validation
  localization, C# union types in request/response bodies, OpenAPI 3.2 by default (SSE itemSchema,
  HTTP QUERY, binary responses, [Obsolete] -> deprecated), native OpenTelemetry tracing without the
  instrumentation package, [ShortCircuit], Zstandard compression and the bundled mcpserver template.
  USE FOR: "validate against the database", "async validation", "unique email/number validation",
  "localize validation messages", "OpenAPI 3.2", "OpenTelemetry tracing for ASP.NET Core",
  "health endpoint skip middleware", "zstd compression", in projects targeting net11.0 or later.
  DO NOT USE FOR: net10.0 or earlier projects, Blazor UI components, migrating from .NET 10 (use
  Microsoft's migrate-dotnet10-to-dotnet11 skill for the upgrade itself).
---

# ASP.NET Core 11

Facts below match ASP.NET Core 11 RC2 / GA. Code in `examples/` compiles and runs on SDK 11.0.100-rc.2.

## Async validation (Minimal APIs)

ASP.NET Core 10 added `AddValidation()`. ASP.NET Core 11 runs ASYNC validators too. Never block on I/O in
`IsValid`, and never call the database from a FluentValidation-style sync rule with `.Result`.

```csharp
public sealed class UniqueOrderNumberAttribute : AsyncValidationAttribute
{
    // The sync IsValid is abstract too. Throw when the attribute is async-only.
    protected override ValidationResult? IsValid(object? value, ValidationContext context) =>
        throw new InvalidOperationException("Validate this attribute with IsValidAsync.");

    protected override async Task<ValidationResult?> IsValidAsync(
        object? value, ValidationContext context, CancellationToken cancellationToken)
    {
        var dbContext = context.GetRequiredService<AppDbContext>();

        if (value is string number &&
            await dbContext.Orders.AnyAsync(o => o.Number == number, cancellationToken))
        {
            return new ValidationResult($"Order {number} already exists.");
        }

        return ValidationResult.Success;
    }
}

public sealed record CreateOrderRequest(
    [Required, UniqueOrderNumber] string Number,
    [Range(1, int.MaxValue)] int CustomerId,
    [Range(0.01, 1_000_000)] decimal Amount);

builder.Services.AddValidation();
app.MapPost("/orders", (CreateOrderRequest request) => ...); // validated before the handler runs
```

- `AsyncValidationAttribute` and `IAsyncValidatableObject` live in `System.ComponentModel.DataAnnotations`.
- `ValidationContext.GetRequiredService<T>()` resolves scoped services (DbContext) from the request scope.
- Cross-property rules: implement `IAsyncValidatableObject.ValidateAsync(...)` returning
  `IAsyncEnumerable<ValidationResult>`, and throw from the sync `Validate` (see `examples/Validation.cs`).
- Failures return `400` with `{"errors":{"Number":["Order ORD-001 already exists."]}}`.
- Async attributes on the same member run concurrently; collection items validate in parallel.
- `ValidatableTypeAttribute` and `SkipValidationAttribute` are no longer experimental.
- Options: `IAsyncStartupValidator` replaces the now-obsolete `IStartupValidator`. Reading
  async-validated options synchronously throws.

## Validation localization

No extra package. `AddLocalization()` before `AddValidation()` turns it on:

```csharp
builder.Services.AddLocalization();
builder.Services.AddValidation();

[ValidatableType]
public sealed class CustomerModel
{
    [Display(Name = "CustomerName")]          // resource key
    [Required(ErrorMessage = "NameRequired")] // resource key
    public string? Name { get; set; }
}
```

Key fallback order: explicit `ErrorMessage`, then `{Type}_{Member}_{Attribute}_Error`, `{Type}_{Attribute}_Error`,
`{Attribute}_Error`. Register a custom `IStringLocalizerFactory` to load messages from a database.
Use `ValidationOptions.LocalizerProvider` for a shared resource file.

## OpenAPI 3.2 by default

- `AddOpenApi()` now generates OpenAPI **3.2.0** (Microsoft.OpenApi 3.x, which has breaking API changes for
  custom transformers). Fall back with `options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;`
  (`using Microsoft.OpenApi;`).
- SSE: return `TypedResults.ServerSentEvents(IAsyncEnumerable<SseItem<T>>)` and the document gets an
  `itemSchema` for `text/event-stream`. A handler that returns `IAsyncEnumerable<SseItem<T>>` directly is
  serialized as JSON, not SSE.
- HTTP QUERY: `app.MapMethods("/orders/search", ["QUERY"], (SearchRequest r) => ...)` appears as `query`
  in 3.2 documents.
- `[Obsolete]` on endpoints, types or properties becomes `deprecated: true`.
- `TypedResults.File(bytes)` + `.Produces<FileContentResult>(contentType: MediaTypeNames.Application.Octet)`
  documents `type: string, format: binary`.
- Unions are described with `anyOf`.

## Native OpenTelemetry tracing

ASP.NET Core 11 writes OpenTelemetry semantic-convention attributes (`http.request.method`, `url.path`,
`http.response.status_code`, `server.address`) on its own activity. Don't add
`OpenTelemetry.Instrumentation.AspNetCore` / `AddAspNetCoreInstrumentation()` for server spans:

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddSource("Microsoft.AspNetCore")
        .AddOtlpExporter());
```

Turn the attributes off with the AppContext switch `Microsoft.AspNetCore.Hosting.SuppressActivityOpenTelemetryData`.
Kestrel also reports TLS handshake observability data.

## Smaller features

- **`[ShortCircuit]`**: `app.MapGet("/health", [ShortCircuit] () => "Healthy");` runs right after routing and
  skips auth/CORS/other middleware. Works on MVC controllers/actions. `[ShortCircuit(404)]` sets the status.
- **Endpoint filters see binding failures**: with any filter configured, the filter pipeline runs even when
  binding fails (`HttpContext.Response.StatusCode == 400`). In Development set
  `RouteHandlerOptions.ThrowOnBadRequest = false` to observe it.
- **Zstandard**: `AddResponseCompression()` and `AddRequestDecompression()` support zstd by default. Tune with
  `builder.Services.Configure<ZstandardCompressionProviderOptions>(o => o.CompressionOptions = new ZstandardCompressionOptions { Quality = 6 });`
  (`ZstandardCompressionOptions` is in `System.IO.Compression`).
- **`IOutputCachePolicyProvider`**: resolve output cache policies dynamically (per tenant, from config/DB).
- **Rate limiting**: `FixedWindowRateLimiter` reports an accurate `RetryAfter`.
- **Identity** uses `TimeProvider` (inject `FakeTimeProvider` in tests).
- **MCP server template** ships in the SDK: `dotnet new mcpserver -o MyMcpServer`.
- **Unions** in JSON bodies: see the `csharp-15-unions` skill.

## Gotchas Claude gets wrong

- Writing a sync `IsValid` that calls `.Result`/`.Wait()` on a DB query. Use `AsyncValidationAttribute`.
- Expecting OpenAPI 3.0/3.1 output by default. It's 3.2 now.
- Adding `AddAspNetCoreInstrumentation()` in new net11.0 projects. Use `AddSource("Microsoft.AspNetCore")`.
- Installing `Microsoft.McpServer.ProjectTemplates`. The `mcpserver` template is bundled.
- `app.UseAntiforgery()` is no longer required in Blazor Web Apps (CSRF protection is on by default).

## Examples

- `examples/Validation.cs`: async attribute, `IAsyncValidatableObject`, localized model.
- `examples/Program.cs`: OpenAPI 3.2, OTel, Zstandard, `[ShortCircuit]`, `QUERY`, validation wiring.
- `references/openapi-and-validation.md`: verified HTTP responses and OpenAPI output.
