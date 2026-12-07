# What [ApiController] did, and how to keep it

`[ApiController]` turns on five behaviors (Microsoft Learn, "Create web APIs with ASP.NET Core"):
attribute routing requirement, automatic HTTP 400 responses, binding source parameter inference,
multipart/form-data request inference, and ProblemDetails for error status codes. Each can be switched
off in `ConfigureApiBehaviorOptions` (`SuppressModelStateInvalidFilter`,
`SuppressInferBindingSourcesForParameters`, `SuppressConsumesConstraintForFormFileParameters`,
`SuppressMapClientErrors`). Read those options first: a suppressed behavior must stay off after the
migration too.

## Automatic 400: DataAnnotations

```csharp
builder.Services.AddValidation();   // Microsoft.Extensions.Validation, in the shared framework on net10.0

public sealed record CreateShipmentRequest(
    [Required, StringLength(20)] string OrderId,
    [Required] string Carrier,
    [Required, EmailAddress] string ReceiverEmail,
    [Range(0.1, 1000)] decimal WeightKg);
```

- A source generator finds types used as endpoint parameters (and their base types) and adds a
  validation endpoint filter to each endpoint. It validates route, query, header and body values.
- It only sees types in the assembly where `AddValidation()` is called. Measured: an endpoint mapped
  in a class library was not validated while only the host called it; calling it in the library's own
  `Add<Module>()` fixed it. Calling it from several assemblies works.
- Other types: mark them `[ValidatableType]`. Skip an endpoint with `.DisableValidation()`.
- `IValidatableObject` works for cross-property rules.
- The response is a 400 `HttpValidationProblemDetails`, written through `IProblemDetailsService`, keys
  are property names (`OrderId`) or the parameter name for simple parameters (`page`), same as MVC
  model state keys for body properties (measured).
- It doesn't reject unknown JSON properties (neither did MVC). Set
  `JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow` if you want that.
- Record parameters: MVC validates attributes on the constructor parameter. Measured on .NET 10: with
  `[property: Required]` MVC accepted an empty `OrderId` (201), while `AddValidation()` returned 400.
- It does not document the 400 in OpenAPI (measured). Add `.ProducesValidationProblem()`.

## Automatic 400: FluentValidation

`FluentValidation.AspNetCore` auto-validation plugs into MVC model validation only, and nuget.org marks
the package deprecated (reason: Legacy). For endpoints use a filter (`examples/after/ValidationFilter.cs`):

```csharp
group.MapPost("/{number}/cancel", Cancel)
    .WithRequestValidation<CancelShipmentRequest>()      // AddEndpointFilter<ValidationFilter<T>>() + ProducesValidationProblem()
    .AddEndpointFilter<RequireCarrierHeaderEndpointFilter>();
```

- `AddEndpointFilter<TFilter>()` creates the filter per request from the request services, so a scoped
  `IValidator<T>` (the `AddValidatorsFromAssembly` default) resolves fine (measured in Development
  with scope validation on).
- `result.ToDictionary()` gives the same keys and messages MVC auto-validation produced (measured:
  `{"Reason":["'Reason' must not be empty."]}` in both).
- If the repo validates inside each handler (`validator.ValidateAsync` then `Results.ValidationProblem`)
  keep doing that; it is a convention, not a bug.
- Don't run both DataAnnotations and FluentValidation on the same type; pick the one the controller used.

## ProblemDetails for error status codes

`[ApiController]` turned `NotFound()`, `Conflict()`, `BadRequest()` without a body into ProblemDetails
(`type` rfc9110 link, `title`, `status`, `traceId`). Endpoints write an empty body. Register both:

```csharp
builder.Services.AddProblemDetails();
app.UseExceptionHandler();
app.UseStatusCodePages();
```

Measured: empty `TypedResults.NotFound()` and `TypedResults.Conflict()` then produce the same JSON
fields as the controller, with `Content-Type: application/problem+json`. Returning
`TypedResults.NotFound(new ProblemDetails { ... })` instead writes your object as is, without `traceId`.
Use `TypedResults.Problem(...)` when you need a `detail`; it goes through `IProblemDetailsService`.

## Binding failures (malformed JSON, `?page=abc`, missing file)

MVC put these into model state and returned a ValidationProblem with `errors`. Minimal APIs log at
Debug and return a bare 400, or throw `BadHttpRequestException` when
`RouteHandlerOptions.ThrowOnBadRequest` is true, which is the default in Development. Measured with
`UseExceptionHandler`: Production 400 "Bad Request" without `errors`, Development 500.

Fix: always throw, and convert in one place (`examples/after/BadRequestExceptionHandler.cs`):

```csharp
builder.Services.AddExceptionHandler<BadRequestExceptionHandler>();
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
```

Measured result in both environments: 400 with
`"errors":{"request":["Failed to read parameter \"CreateShipmentRequest request\" from the request body as JSON."]}`.
Keys differ from MVC (`$.weightKg`, `Page`); if a client parses those keys, tell the user. On .NET 10
an exception handled by an `IExceptionHandler` is not logged as an error (no `fail` lines, measured).

## Binding source differences

| Case | Controller with [ApiController] | Minimal API |
|---|---|---|
| Complex parameter on POST/PUT/PATCH | Body | Body |
| Complex parameter on GET/DELETE | Body (inferred) | App fails at startup: "Body was inferred but the method does not allow inferred body parameters" (measured). Use `[AsParameters]` or `[FromBody]` |
| `[FromQuery] SearchQuery q` | Binds properties | Build error ASP0020. Use `[AsParameters]` |
| Missing optional query value in `[AsParameters]` | Keeps property initializer | Non-nullable property is required: 400. Use record default values or nullable |
| `IFormFile` | Form, no antiforgery | Form + antiforgery metadata: 500 without services, 400 without token |
| `[FromForm] ComplexType` | Supported | Supported (.NET 8+); empty strings become null on .NET 10 |
| Body content types | `application/json`, `text/json`, `application/*+json` | `application/json` and `+json` types; `text/json` gets 415 (measured) |
| Custom `IModelBinder` | Supported | Not supported. `static bool TryParse(string, IFormatProvider, out T)`, `static ValueTask<T?> BindAsync(HttpContext, ParameterInfo)` or `IBindableFromHttpContext<T>` |
| `[BindNever]`, `[BindRequired]` | Supported | Not supported (Microsoft Learn) |

## Measured before and after (same 25 requests)

| Request | Controller | Endpoint (with the setup above) |
|---|---|---|
| Valid create | 201, absolute Location | Same |
| Duplicate create | 409 ProblemDetails | Same |
| Invalid body | 400 ValidationProblem | Same keys and messages |
| Malformed JSON, wrong type, empty body | 400 with `errors` | 400 with `errors.request` |
| No token, wrong role | 401, 403 | Same |
| Unknown number | 404 ProblemDetails | Same |
| Search with no query string | 200, defaults | Same (record with defaults) |
| `?page=abc`, `?status=Lost` | 400 with `errors.Page` / `errors.Status` | 400 with `errors.request` |
| Missing `X-Carrier-Id` header | 400 from the action filter | 400 from the endpoint filter, plus `type` and `traceId` |
| Upload over the size limit | 400 | 413 |
| Upload with the wrong field name | 400 `errors.file` | 400 `errors.request` |
| Error `Content-Type` with class `[Produces("application/json")]` | `application/json` | `application/problem+json` |
