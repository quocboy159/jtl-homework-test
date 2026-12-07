# Filters, authorization, rate limiting, caching and versioning

## Action filter to endpoint filter

Before (`examples/before/RequireCarrierHeaderFilter.cs`) and after
(`examples/after/RequireCarrierHeaderEndpointFilter.cs`):

```csharp
// MVC: short-circuit by setting context.Result, continue with await next()
public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
{
    if (!context.HttpContext.Request.Headers.TryGetValue("X-Carrier-Id", out var carrierId))
    {
        context.Result = new ObjectResult(new ProblemDetails { ... }) { StatusCode = 400 };
        return;
    }
    await next();
}

// Endpoint: short-circuit by returning a result, continue with return await next(context)
public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
{
    if (!context.HttpContext.Request.Headers.TryGetValue("X-Carrier-Id", out var carrierId))
    {
        return TypedResults.Problem(statusCode: 400, title: "Missing carrier", detail: "...");
    }
    return await next(context);
}
```

| MVC piece | Endpoint version |
|---|---|
| `context.ActionArguments["request"]` | `context.Arguments.OfType<T>()` or `context.GetArgument<T>(index)` |
| `context.ActionDescriptor.DisplayName` | `context.HttpContext.GetEndpoint()?.DisplayName` |
| `context.Result = ...` | `return` a result |
| `OnActionExecuted` / result filters | Code after `await next(context)`; the return value is the handler's result |
| `[ServiceFilter<T>]` + `AddScoped<T>()` | `.AddEndpointFilter<T>()`, no registration needed (built per request from request services) |
| `[TypeFilter(typeof(T), Arguments = ...)]` | `.AddEndpointFilter(new T(args))` or a filter factory |
| Filter that reads action attributes | `.AddEndpointFilterFactory((ctx, next) => ...)` reading `ctx.MethodInfo` / endpoint metadata |
| Global filter (`options.Filters.Add`) | `.AddEndpointFilter<T>()` on the root group |
| `IExceptionFilter` | `IExceptionHandler` + `app.UseExceptionHandler()` (applies to both styles) |
| `IResourceFilter`, `IAlwaysRunResultFilter` | Middleware, or a filter on the group |
| `IAuthorizationFilter` | An authorization policy + `.RequireAuthorization("policy")` |

Order: filters run in the order you add them; the first added is the outermost. Group filters run
before endpoint filters. MVC ran its model state check before your action filters, so add the
validation filter first. Built-in `AddValidation()` validation ran before a filter added on the same
endpoint (measured: an invalid body with a missing header returned the validation error).

## Authorization

```csharp
var group = app.MapGroup("/api/shipments").RequireAuthorization();          // class [Authorize]
group.MapPost("/", Create).RequireAuthorization(ShipmentPolicies.Write);       // action [Authorize(Policy)]
group.MapGet("/{number}/tracking", GetTracking).AllowAnonymous();              // action [AllowAnonymous]
```

- Policies on the group and the endpoint combine (both must pass), like class plus action attributes.
- `[Authorize(Roles = "a,b")]` -> `.RequireAuthorization(p => p.RequireRole("a", "b"))` or a named policy.
- `[Authorize]` attributes on a handler method or lambda also work; pick one style per repo.
- A global `AuthorizeFilter` in `AddControllers` does nothing for endpoints (measured: 200 without a
  token). Use group `.RequireAuthorization()`, or `FallbackPolicy` to require auth everywhere
  (`.AllowAnonymous()` still opts out).
- Measured: 401 and 403 bodies and `WWW-Authenticate` headers were identical before and after.

## Rate limiting and caching

- `[EnableRateLimiting("p")]` -> `.RequireRateLimiting("p")`; `[DisableRateLimiting]` -> `.DisableRateLimiting()`.
  Policies and `UseRateLimiter()` stay as they are. Policy design is out of scope here.
- `[OutputCache(PolicyName = "p")]` / `[OutputCache(Duration = 30)]` -> `.CacheOutput("p")` /
  `.CacheOutput(p => p.Expire(TimeSpan.FromSeconds(30)))`.
- `[ResponseCache]` only sets headers through an MVC filter; on an endpoint nothing happens (measured).
  Move to output caching or write `Cache-Control` in the handler or an endpoint filter.
- `[RequestSizeLimit(n)]` -> `.WithMetadata(new RequestSizeLimitAttribute(n))` (the attribute implements
  `IRequestSizeLimitMetadata`). Over the limit: 413 on the endpoint, 400 in MVC (measured).
- `[RequestTimeout]`, `[EnableCors]`, `[DisableCors]` -> `.WithRequestTimeout()`, `.RequireCors()`.

## API versioning with Asp.Versioning

Packages checked on nuget.org (Nov 30, 2026), all MIT, net10.0:

| Package | Version | Needed for |
|---|---|---|
| `Asp.Versioning.Http` | 10.2.3 | Minimal API version sets |
| `Asp.Versioning.Mvc` | 10.2.1 | Controllers (only while some remain) |
| `Asp.Versioning.Mvc.ApiExplorer` | 10.2.1 | API explorer groups per version |
| `Asp.Versioning.OpenApi` | 10.2.3 | `AddOpenApi()` per version with Microsoft.AspNetCore.OpenApi |

Setup: `examples/after/ApiVersioningSetup.cs`.

```csharp
builder.Services.AddShipmentApiVersioning();   // AddApiVersioning(...).AddMvc().AddApiExplorer(...).AddOpenApi()
// ...
app.MapOpenApi().WithDocumentPerVersion();

var shipments = app.MapVersionedShipmentsGroup();    // /api/v{version:apiVersion}/shipments + version set
shipments.MapGet("/{number}", GetByNumberV1).MapToApiVersion(1);
shipments.MapGet("/{number}", GetByNumberV2).MapToApiVersion(2);
```

Measured: `/api/v1/...` and `/api/v2/...` hit their handlers with `api-supported-versions: 1, 2`;
`/api/v3/...` returned 404; `/openapi/v1.json` and `/openapi/v2.json` were generated, and endpoints
without a version set appeared in both documents.

- Keep the same version reader the controllers used (URL segment, query string `api-version`, header,
  media type). Changing it breaks clients.
- `.AddMvc()` puts versioning on every controller: unversioned ones started returning 400
  `ApiVersionUnspecified` (measured). Set `AssumeDefaultVersionWhenUnspecified = true` or mark them
  `[ApiVersionNeutral]`.
- Don't also call `builder.Services.AddOpenApi()` when you use `AddApiVersioning().AddOpenApi()`;
  the analyzer reports AV0029 (redundant registration).
- `[MapToApiVersion]` / `[ApiVersion(..., Deprecated = true)]` -> `.MapToApiVersion(x)` /
  `.HasDeprecatedApiVersion(x)` on the version set.
