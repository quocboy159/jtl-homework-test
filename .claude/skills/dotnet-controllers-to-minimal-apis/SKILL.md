---
name: dotnet-controllers-to-minimal-apis
description: >
  Migrate ASP.NET Core MVC controllers to Minimal API endpoints one controller at a time, keeping
  routes, status codes, auth and the OpenAPI document: inventory first, MapGroup per resource with an
  IEndpointModule or Carter scan, re-create [ApiController] behavior (.NET 10 AddValidation(), a
  FluentValidation IEndpointFilter, ProblemDetails, binding inference, IFormFile antiforgery),
  TypedResults with Results<T1,T2>, WithName for CreatedAtRoute, endpoint filters, RequireAuthorization,
  rate limiting, output cache, Asp.Versioning, side-by-side hosting and an OpenAPI diff.
  USE FOR: "migrate controllers to minimal APIs", "convert this controller to endpoints", "replace
  ApiController", "action filter to endpoint filter", "keep the same OpenAPI after migrating".
  DO NOT USE FOR: choosing an API style (dotnet-choose-api-style), removing MediatR
  (dotnet-remove-mediatr), new features (dotnet-add-feature), missing integration tests
  (dotnet-write-integration-tests), OpenAPI polish (dotnet-add-openapi-docs).
---

# Migrate Controllers to Minimal APIs

Examples compile on .NET 10 (SDK 10.0.401) in scratch net10.0 apps (Microsoft.AspNetCore.OpenApi 10.0.15,
FluentValidation 12.2.0, Asp.Versioning 10.2.x). The before controller and the after endpoints got the
same 25 requests; "measured" means the value comes from diffing those responses and OpenAPI documents.

## Check first

1. Read `AGENTS.md` / `CLAUDE.md`. Still deciding whether to leave controllers? Use dotnet-choose-api-style.
2. Find existing Minimal API endpoints. Reuse the repo's abstraction (`IEndpoint`, `IApiEndpoint`, Carter
   `ICarterModule`); never add a second one. None: use the small `IEndpointModule` below.
3. Find the integration tests that call the controller. None: capture responses per action (success,
   400, 401/403, 404) before changing code, and suggest dotnet-write-integration-tests.
4. Save the OpenAPI document from the running app now (Step 7). It is the contract you keep.
5. One controller per change. Modular monolith template: read `references/templates.md`.

## Step 1: inventory the controller

Per action: full route (class `[Route]` + template, `[controller]` tokens, constraints), verb, route `Name`,
parameters and binding sources, return type, `[ProducesResponseType]`, `[Consumes]`/`[Produces]`, auth,
filters, rate limiting, caching, `[RequestSizeLimit]`, `[ApiVersion]`, model binders. App-wide: global
filters, `ConfigureApiBehaviorOptions`, MVC `AddJsonOptions`, formatters. Commands: `references/inventory.md`.

## Step 2: one module per resource, one group per route prefix

```csharp
public sealed class ShipmentEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/shipments")      // the controller's [Route]
            .WithTags("Shipments")                       // the controller name was the tag
            .RequireAuthorization();                     // class-level [Authorize]

        group.MapGet("/{number}", GetByNumber)
            .WithName(ShipmentRouteNames.GetByNumber)    // [HttpGet(Name = ...)]
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<Results<Ok<ShipmentResponse>, NotFound>> GetByNumber(
        string number, ShipmentService shipments, CancellationToken ct) { ... }
}
```

Rules:
- Copy route templates character for character, constraints (`{id:guid}`) included.
- Handlers are `private static` methods taking services as parameters and calling the same handler or
  service the action called. The migration never changes business code.
- Assembly scan: `AddEndpointModules` + `MapEndpointModules` (`examples/after/EndpointModules.cs`);
  Carter: `AddCarter()` + `MapCarter()`.
- Return `TypedResults` and declare `Results<T1, T2>`; it replaces `[ProducesResponseType]`.

## Step 3: re-create what [ApiController] did

| [ApiController] behavior | Minimal API equivalent |
|---|---|
| Automatic 400 for invalid DataAnnotations | `builder.Services.AddValidation()` (.NET 10) |
| FluentValidation auto-validation | `ValidationFilter<T>` endpoint filter |
| ProblemDetails body on `NotFound()`, `Conflict()` | `AddProblemDetails()` + `UseStatusCodePages()` |
| 400 ValidationProblem on bad JSON or `?page=abc` | `ThrowOnBadRequest = true` + `BadRequestExceptionHandler` |
| `[FromBody]` inferred for complex types | Same for POST/PUT/PATCH; never for GET, DELETE, HEAD, OPTIONS |
| `[FromQuery]` on a complex query object | `[AsParameters]` on a record with default values |
| `IFormFile` inferred as multipart form | Same, plus antiforgery: `.DisableAntiforgery()` for token APIs |

```csharp
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BadRequestExceptionHandler>();
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
builder.Services.AddValidation();
// after Build(): app.UseExceptionHandler(); app.UseStatusCodePages();
```

Rules:
- `AddValidation()` only discovers types in the assembly that calls it: call it in every project that
  maps endpoints. Put attributes on record parameters, not `[property: ...]`.
- FluentValidation: `.WithRequestValidation<T>()` (`examples/after/ValidationFilter.cs`), added first so
  it runs before other filters, as MVC's model state filter did. More: `references/apicontroller-parity.md`.

## Step 4: results, route names and OpenAPI metadata

- `CreatedAtAction`/`CreatedAtRoute` -> `TypedResults.CreatedAtRoute(value, routeName, routeValues)`
  plus `.WithName(routeName)` on the target. The Location header stays absolute (measured).
- Empty `TypedResults.NotFound()` / `Conflict()` + `.ProducesProblem(code)` gives the body and the
  documented response `[ApiController]` gave.
- `[ProducesResponseType<ValidationProblemDetails>(400)]` -> `.ProducesValidationProblem()`. Built-in
  validation doesn't document its 400 (measured); `WithRequestValidation<T>()` does.
- `.WithName` sets the operationId: add it only where the action had a route `Name`.
- `[Consumes("application/json")]` -> `.Accepts<T>("application/json")`; drop `[Produces("application/json")]`.

## Step 5: filters, authorization, rate limiting, caching, versioning

| Controller | Minimal API |
|---|---|
| `[Authorize]`, `[Authorize(Policy = "p")]` | `.RequireAuthorization()`, `.RequireAuthorization("p")` |
| `[AllowAnonymous]` on an action | `.AllowAnonymous()` on the endpoint (wins over the group) |
| Global `AuthorizeFilter` | Group `.RequireAuthorization()` or a `FallbackPolicy` |
| `IAsyncActionFilter`, `[ServiceFilter<T>]` | `IEndpointFilter` + `.AddEndpointFilter<T>()` |
| `IExceptionFilter` | `IExceptionHandler` |
| `[EnableRateLimiting("p")]` | `.RequireRateLimiting("p")` |
| `[OutputCache(PolicyName = "p")]` | `.CacheOutput("p")` |
| `[ResponseCache]` | Nothing; use `.CacheOutput` or set `Cache-Control` yourself |
| `[RequestSizeLimit(n)]` | `.WithMetadata(new RequestSizeLimitAttribute(n))` |
| Custom `IModelBinder` | `static TryParse` / `BindAsync` on the type, or `[AsParameters]` |
| `[ApiVersion]` (Asp.Versioning.Mvc) | `NewApiVersionSet()` + `.WithApiVersionSet()` + `.MapToApiVersion()` |

Filter conversion, ordering and versioning setup: `references/filters-auth-and-versioning.md`.

## Step 6: run both styles side by side

`AddControllers()` + `MapControllers()` stay next to `AddEndpointModules(...)` + `MapEndpointModules()`
until the last controller is gone (`examples/after/Program.cs`).

Rules:
- Delete the migrated controller in the same change. Two handlers for one route throw
  `AmbiguousMatchException`; an unmapped controller still appears in the OpenAPI document (measured).
- Copy MVC-only settings (JSON options, global filters, global auth) to endpoints. Remove MVC
  registration and MVC-only packages (`Asp.Versioning.Mvc`, `FluentValidation.AspNetCore`) last.

## Step 7: verify parity

1. Save `/openapi/v1.json` (or Swashbuckle's `swagger.json`) before and after, then run
   `bash examples/compare-openapi.sh before.json after.json`. Explain every remaining line; the
   expected ones are in `references/openapi-and-parity.md`.
2. Run the existing integration tests unchanged. A test you must edit is a client you broke.
3. Replay the requests captured in Check first and compare status codes and bodies.

## Gotchas Claude gets wrong

1. **Calls `AddValidation()` only in the host** of a modular solution. Types in other assemblies are not
   validated: a module endpoint returned 200 for an invalid body until the module called it (measured).
2. **Copies `[property: Required]` from a positional record.** MVC ignored those attributes (the invalid
   body got 201, measured); `AddValidation()` enforces them. Report the new 400s as a behavior change.
3. **Expects MVC global filters to cover endpoints.** A global `AuthorizeFilter` doesn't apply: the
   endpoint answered 200 anonymously (measured). Put `.RequireAuthorization()` on the group.
4. **Keeps MVC `AddJsonOptions` as the only JSON config.** Endpoints ignore it; enums came back as
   numbers (measured). Add `ConfigureHttpJsonOptions` with the same settings.
5. **Returns empty `TypedResults.NotFound()` without `AddProblemDetails()` + `UseStatusCodePages()`.**
   The body is empty. With both, type, title, status and traceId match `[ApiController]` (measured).
   `UseStatusCodePages` also adds bodies to empty 401/403/405 responses.
6. **Trusts default bad-request handling.** Malformed JSON, `?page=abc` or an unknown enum return a bare
   `400 Bad Request` in Production and `500` in Development with `UseExceptionHandler`, because
   `ThrowOnBadRequest` defaults to true there (measured). `WebApplicationFactory` tests run in
   Development. Use the Step 3 handler: 400 with `errors.request` in both.
7. **Uses `[FromQuery]` on a complex type.** Build error ASP0020 (measured). Use `[AsParameters]`.
8. **Keeps `int Page { get; init; } = 1` in an `[AsParameters]` class.** The property is required and a
   missing `?page` returns 400 (measured). Use a record with default parameter values.
9. **Forgets antiforgery on `IFormFile`/`[FromForm]`.** Without antiforgery services the endpoint throws
   500 "contains anti-forgery metadata, but a middleware was not found"; with them, token-less clients
   get 400 (measured). Bearer-token APIs: `.DisableAntiforgery()`. Cookie-auth browser forms: keep it.
10. **Adds `WithName` everywhere.** It becomes the operationId and generated clients (NSwag, Kiota)
    rename methods. Name only what had `Name =`.
11. **Leaves `WithTags` out.** The default tag becomes the application name, not the controller name.
12. **Orders filters wrong.** Endpoint filters run in the order added (first = outermost). MVC ran model
    validation before action filters; built-in validation already runs first (measured).
13. **Assumes the same status for oversized uploads.** `[RequestSizeLimit]` gave 400 through model
    state in MVC and gives 413 on an endpoint (measured).
14. **Assumes the same content types.** Endpoints read only `application/json` bodies (`text/json` got
    415, measured). `TypedResults.Ok(null)` is 200 with no body (MVC: 204); `TypedResults.Ok("x")` is
    JSON `"x"` (MVC: `text/plain`).
15. **Moves `[ResponseCache]` onto an endpoint.** It is an MVC filter: no `Cache-Control` (measured).
16. **Keeps `FluentValidation.AspNetCore`.** Its auto-validation is MVC-only and the package is
    deprecated on nuget.org ("Legacy"). Use the endpoint filter, then remove the package.
17. **Adds `Asp.Versioning.Mvc` and breaks unversioned controllers.** They return 400
    `ApiVersionUnspecified` (measured) unless `AssumeDefaultVersionWhenUnspecified` or `[ApiVersionNeutral]`.
18. **Changes the OpenAPI generator, TFM or SDK in the same change.** The diff fills with noise
    (3.0 vs 3.1 vs 3.2, nullable shapes). Migrate first, upgrade later.

## .NET 11 note

OpenAPI defaults to 3.2 (don't diff across the upgrade), endpoint filters run after binding failures when
`ThrowOnBadRequest` is false, and validation gets async attributes. See the aspnetcore-11 skill.

## Files

| File | Covers |
|---|---|
| `references/inventory.md` | grep commands, inventory table, attribute-to-endpoint map |
| `references/apicontroller-parity.md` | Validation, ProblemDetails, binding, measured bodies before and after |
| `references/filters-auth-and-versioning.md` | Filters, auth, rate limits, caching, Asp.Versioning |
| `references/openapi-and-parity.md` | OpenAPI diff, build-time documents, expected differences |
| `references/templates.md` | Where endpoints live in the modular monolith template |
| `examples/before/`, `examples/shared/` | The controller, its action filter, contracts used by both |
| `examples/after/` | Endpoints, module scan, host, validation filter, bad-request handler, versioning |
| `examples/compare-openapi.sh` | Operation-by-operation OpenAPI diff (`--full` diffs whole documents) |
