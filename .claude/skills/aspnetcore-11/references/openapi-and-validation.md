# Verified Behavior (ASP.NET Core 11 RC2)

These results come from running `examples/Program.cs` against SQLite.

## Async validation attribute

`POST /orders` with an existing order number:

```http
HTTP/1.1 400 Bad Request

{"title":"One or more validation errors occurred.","status":400,
 "errors":{"Number":["Order ORD-001 already exists."]}}
```

A new number returns `201 Created`.

## IAsyncValidatableObject

`POST /shipments/schedule` with an unknown order and a past date returns both errors:

```http
HTTP/1.1 400 Bad Request

{"title":"One or more validation errors occurred.","status":400,
 "errors":{"OrderNumber":["Order ORD-404 doesn't exist."],
           "PickupDate":["Pickup date can't be in the past."]}}
```

## OpenAPI

- `GET /openapi/v1.json` reports `"openapi": "3.2.0"`.
- `MapMethods("/orders/search", ["QUERY"], ...)` is listed under the `query` operation of the path.

## [ShortCircuit]

`GET /health` returns `200 OK` without running the rest of the middleware pipeline.

## Native OpenTelemetry

With `AddSource("Microsoft.AspNetCore")` and the console exporter, each request activity includes
`http.request.method: GET` and `url.path: /health` without `OpenTelemetry.Instrumentation.AspNetCore`.
