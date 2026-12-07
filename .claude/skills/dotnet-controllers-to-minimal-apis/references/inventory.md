# Inventory before you migrate

Do the inventory for the whole API once (it tells you the order) and in detail for the controller you
migrate next. Write it down in the PR description; reviewers check the endpoints against it.

## Find everything controller-specific

```bash
# Controllers and their routes
grep -rlE ': *(ControllerBase|Controller)\b' --include='*.cs' src
grep -rnE '\[(Route|Http(Get|Post|Put|Patch|Delete))\(' --include='*.cs' src

# Behavior that must be re-created
grep -rnE '\[(ApiController|Authorize|AllowAnonymous|ProducesResponseType|Produces|Consumes|ApiVersion|MapToApiVersion|ApiVersionNeutral)' --include='*.cs' src
grep -rnE '\[(ServiceFilter|TypeFilter|EnableRateLimiting|DisableRateLimiting|OutputCache|ResponseCache|RequestSizeLimit|RequestFormLimits|DisableRequestSizeLimit)' --include='*.cs' src
grep -rnE 'I(Async)?(Action|Result|Exception|Resource|Authorization)Filter|ActionFilterAttribute|IModelBinder|ModelBinder\(' --include='*.cs' src

# App-wide MVC configuration
grep -rnE 'AddControllers|AddMvc|Filters\.Add|ConfigureApiBehaviorOptions|AddJsonOptions|AddNewtonsoftJson|AddXmlSerializerFormatters|AddFluentValidation|ModelState\.' --include='*.cs' src
```

`ModelState.` inside actions means manual validation or `SuppressModelStateInvalidFilter = true`.
`AddNewtonsoftJson` means the JSON shape may differ from System.Text.Json (null handling, enum
names, `$type`). Minimal APIs only use System.Text.Json; diff the response bodies, not just status codes.

## Per-action record

| Field | Example (`ShipmentsController.Create`) |
|---|---|
| Verb + full route | `POST /api/shipments` |
| Route name | none (`GetByNumber` has `GetShipmentByNumber`) |
| Parameters, source | `CreateShipmentRequest` body (inferred), `CancellationToken` |
| Returns | 201 `ShipmentResponse` via `CreatedAtRoute`, 400 validation, 409 `Conflict()` |
| Auth | class `[Authorize]` + `[Authorize(Policy = "shipments:write")]` |
| Filters | none on this action (`Cancel` has `[ServiceFilter<RequireCarrierHeaderFilter>]`) |
| Other metadata | `[EnableRateLimiting("shipment-writes")]`, class `[Produces("application/json")]` |
| Tests that call it | list them; none means capture responses first |

## Attribute and API map

| Controller | Minimal API |
|---|---|
| `[Route("api/[controller]")]` | `MapGroup("/api/shipments")`; resolve the token yourself, keep the casing clients use |
| `[HttpGet("{id:guid}", Name = "X")]` | `group.MapGet("/{id:guid}", ...).WithName("X")` |
| `[HttpGet]` with no template | `group.MapGet("/", ...)` (same URL as the group prefix) |
| `ActionResult<T>`, `IActionResult` | `Results<Ok<T>, NotFound, ...>` from `TypedResults` |
| `Ok(x)`, `NoContent()`, `NotFound()`, `Conflict()`, `BadRequest()` | `TypedResults.Ok(x)`, `.NoContent()`, `.NotFound()`, `.Conflict()`, `.BadRequest()` |
| `CreatedAtAction(nameof(Get), new { id }, x)` | `TypedResults.CreatedAtRoute(x, "GetX", new { id })` + `.WithName("GetX")` on Get |
| `Problem(...)`, `ValidationProblem(ModelState)` | `TypedResults.Problem(...)`, `TypedResults.ValidationProblem(errors)` |
| `File(bytes, type, name)`, `PhysicalFile` | `TypedResults.File(...)`, `TypedResults.PhysicalFile(...)` |
| `[FromRoute]`, `[FromQuery]`, `[FromHeader]`, `[FromBody]`, `[FromForm]` | Same attributes; simple types infer route or query |
| `[FromQuery] ComplexType q` | `[AsParameters] ComplexType q` |
| `[FromServices] IService s` | `IService s` (inferred from DI) |
| `User`, `HttpContext`, `Request` | `ClaimsPrincipal user`, `HttpContext context`, `HttpRequest request` parameters |
| `[ProducesResponseType(404)]` | Declared by the `Results<...>` type, or `.Produces(404)` / `.ProducesProblem(404)` |
| `[Consumes("application/json")]` | `.Accepts<T>("application/json")` |
| `[ApiExplorerSettings(IgnoreApi = true)]` | `.ExcludeFromDescription()` |
| `[Tags]` / controller name | `.WithTags("...")` on the group |
| `[EndpointSummary]`, `[EndpointDescription]` | Same attributes on the handler, or `.WithSummary()` / `.WithDescription()` |

## Pick the order

Migrate the smallest, best-tested controller first to settle the module, validation and error setup.
Leave controllers with custom model binders, OData, content negotiation (XML) or heavy filter use to
last; some of them may stay controllers. Mixing styles is supported indefinitely.
