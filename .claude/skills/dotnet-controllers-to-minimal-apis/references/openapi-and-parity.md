# OpenAPI parity and verification

The OpenAPI document is the contract generated clients are built from. Capture it before the first
change and compare after each controller.

## Capture the document

| Generator in the repo | Runtime URL | Build-time option |
|---|---|---|
| Microsoft.AspNetCore.OpenApi (`AddOpenApi` + `MapOpenApi`) | `/openapi/v1.json` | `Microsoft.Extensions.ApiDescription.Server` writes `obj/<Project>.json` on build |
| Swashbuckle (`AddSwaggerGen` + `UseSwagger`) | `/swagger/v1/swagger.json` | Swashbuckle CLI tool |
| NSwag | its configured route | `nswag` CLI |

Keep the generator the repo uses. Switching generators in the same change rewrites schema names,
nullability and content types, and hides real differences.

Build-time with Microsoft.AspNetCore.OpenApi (verified with 10.0.15 on SDK 10.0.401):

```xml
<PackageReference Include="Microsoft.Extensions.ApiDescription.Server" Version="10.0.15">
  <PrivateAssets>all</PrivateAssets>
  <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
</PackageReference>
<!-- optional: <OpenApiDocumentsDirectory>$(MSBuildProjectDirectory)/openapi</OpenApiDocumentsDirectory> -->
```

`dotnet build` then runs the app's startup in a special host and writes the document. Startup code
that needs a database or secrets can fail here; the runtime URL avoids that.

## Compare

```bash
curl -s http://localhost:5000/openapi/v1.json > before.json   # before touching the controller
# migrate, run again
curl -s http://localhost:5000/openapi/v1.json > after.json
bash examples/compare-openapi.sh before.json after.json         # add --full for the whole document
```

The script prints, per operation: operationId, tags, security, parameters (location, name, required),
request content types and schemas, and each response code with content type and schema reference.
No output except "OpenAPI documents match." means the contract held.

## Expected differences (measured on .NET 10 with Microsoft.AspNetCore.OpenApi 10.0.15)

Explain these in the PR instead of "fixing" them:

| Line in the diff | Why | Client impact |
|---|---|---|
| Request body loses `text/json` and `application/*+json` | Endpoints document `application/json` only | Clients that send `text/json` get 415 |
| 400 schema `ValidationProblemDetails` -> `HttpValidationProblemDetails` | Different .NET type, same JSON shape | Generated client type name changes |
| Error content type `application/json` -> `application/problem+json` | Class-level `[Produces("application/json")]` had forced JSON | Usually none |
| 204 had `application/json` content, now no content | Same `[Produces]` side effect | None |
| `multipart/form-data` schema gains `required: ["file"]` | Non-nullable `IFormFile` parameter | More accurate |
| Info title changes | Assembly name | Only if you diff in another project |

Differences that are bugs:

- A missing operation: the endpoint isn't mapped (module not scanned, `MapEndpointModules` not called).
- Tag changed to the application name: `.WithTags(...)` missing on the group.
- operationId appeared or disappeared: `.WithName` added or forgotten.
- A response code disappeared: missing `Results<...>` member or `.ProducesProblem(...)`.
- 404 documented without content: add `.ProducesProblem(404)` next to `Results<..., NotFound>`.
- Parameters changed from optional to required: `[AsParameters]` property without a default.
- Security requirement gone: `.RequireAuthorization()` missing (only visible if the generator adds
  security per operation).
- The same path listed twice or the old controller's shape still there: the controller class is still
  in the project. `AddControllers()` registers it for the API explorer even when its route isn't mapped.

## Behavior checks the document can't show

The document doesn't show bodies of error responses, headers, ordering of filters or auth decisions.

1. Run the existing integration tests without editing them.
2. If there are none, replay a fixed list of requests (an `.http` file or curl script) against the old and
   new build and diff status lines and bodies with `traceId` and `Date` stripped:
   `sed -E 's/"traceId":"[^"]+"//'`. Cover success, validation error, malformed body, 401, 403, 404,
   409 and every filter's short-circuit.
3. Then add proper tests with dotnet-write-integration-tests.

Run the replay in both Production and Development: binding failures behaved differently between them
until `ThrowOnBadRequest` was set explicitly (measured).
