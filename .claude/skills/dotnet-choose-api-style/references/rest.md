# REST: the default, done well

REST with Minimal APIs at Richardson Level 2, OpenAPI and RFC 9457 Problem Details is the default
style. Every client can call it, HTTP caching works, and third parties already know it. Use this file to
describe what "REST" means in the ADR, not to write endpoints.

## Maturity levels

| Level | What it means | Example |
|---|---|---|
| 0 | One URI, everything is a POST (RPC over HTTP, SOAP) | `POST /api/service` |
| 1 | One URI per resource | `/api/shipments`, `/api/carriers` |
| 2 | HTTP methods and status codes used correctly | `GET /api/shipments/10000001` returns 200 or 404 |
| 3 | Hypermedia (HATEOAS): responses carry links to next actions | `"links": [{ "rel": "dispatch", ... }]` |

Rules:
- Target Level 2. Most APIs stop there, and it works: predictable, standard, easy to build.
- Level 3 pays only when clients navigate by links they discover at runtime. Don't call a Level 2 API
  "not real REST" and don't add HATEOAS to make it "correct".

## Resource naming

- Nouns, not verbs: `GET /api/shipments`, not `GET /api/getShipments`. The method is the verb.
- Plural collections: `/api/shipments/{number}` for one item too.
- Lower kebab-case for multi-word resources: `/api/shipment-items`.
- Nest at most two levels: `/api/shipments/{number}/items`. If a resource exists on its own, give it a
  top-level route.
- Query parameters filter, sort and page. They never select an action (`?action=cancel` is wrong).

## Methods and status codes

| Method | Use | Success | Idempotent |
|---|---|---|---|
| GET | Read | 200 | Yes, and safe (no changes) |
| POST | Create, or start work | 201 + `Location`; 202 for async work | No |
| PUT | Replace the whole resource | 200 or 204 | Yes |
| PATCH | Change some fields | 200 or 204 | When designed so |
| DELETE | Remove | 204; 404 if it doesn't exist | Yes |

Client errors: 400 malformed, 401 no or bad credentials, 403 authenticated but not allowed, 404 not
found, 409 conflicts with current state, 422 well-formed but fails business validation, 429 rate
limited. Server errors: 500 unexpected, 503 a dependency is down.

## Errors: Problem Details (RFC 9457)

```csharp
builder.Services.AddProblemDetails();
app.UseExceptionHandler();
app.UseStatusCodePages();

return TypedResults.Problem(statusCode: 404, title: "Shipment not found", detail: $"Shipment '{number}' does not exist");
```

Rules:
- Every error body is Problem Details (`type`, `title`, `status`, `detail`, `instance`); validation
  errors add an `errors` dictionary (`TypedResults.ValidationProblem`).
- Map the project's `Result` errors to status codes in one place, not per endpoint.

## Versioning

- First try not to version: add optional fields, add new endpoints. Neither breaks a client.
- Version only for breaking changes (removed or renamed fields, changed meaning, changed types).
- URI versioning (`/api/v1/shipments`) is the clearest: visible, easy to route in a gateway, easy to
  test. Header (`X-Api-Version`) and media-type versioning work but are easy to forget. Avoid
  query-string versioning: it mixes with filters.
- `Asp.Versioning.Http` (Minimal APIs) or `Asp.Versioning.Mvc` (controllers) handle routing and
  deprecation headers.
- When you add v2, set a deprecation date for v1 and tell the clients you can't force to upgrade.

## OpenAPI and caching

- .NET 9+ ships `Microsoft.AspNetCore.OpenApi`: `builder.Services.AddOpenApi()` and `app.MapOpenApi()`.
  Third parties and client generators depend on it; commit the generated document if you review
  contract changes.
- GET responses can use `Cache-Control`, `ETag` with `304 Not Modified`, a CDN, and output caching. No
  other style in this skill gets HTTP caching this cheaply.

## REST under load

- Chatty screens (3+ calls) are a design smell before they are a GraphQL trigger: one screen-shaped
  endpoint (a small backend-for-frontend route) often fixes it.
- High-volume ingestion from a service: accept batches (`POST /api/scans` with 100 items) instead of one
  request per event. 2,000 events per second becomes 20 requests per second.
- Polling a REST endpoint is the fallback for live data, not the plan: 10,000 open pages polling every
  2 seconds is 5,000 requests per second. `ETag` + `304` makes each poll cheaper, not fewer.
