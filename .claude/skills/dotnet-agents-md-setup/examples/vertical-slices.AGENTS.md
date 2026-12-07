# AGENTS.md

Shipping API: users, carriers, stock and shipments, with JWT auth and per-user access to shipments.
One ASP.NET Core host. Code is split by project (Domain, Core, Infrastructure) and by module folder inside each.

## Stack
- .NET 10 (`net10.0`), ASP.NET Core Minimal APIs, EF Core 10 + PostgreSQL (snake_case), FluentValidation 12
- Own `Result<T>` and `Error` in `src/Common/Modules.Common.Domain/Results/`; ASP.NET Core Identity + JWT; Aspire
- Serilog (console, Seq, OTLP under Aspire) and OpenTelemetry traces and metrics over OTLP
- Tests: xUnit, NSubstitute, EF Core InMemory (unit); Testcontainers PostgreSQL + Respawn (integration); NetArchTest

## Project map
Modules: Carriers, Shipments, Stocks, Users. Each project has one folder per module.
- `src/Core/<Module>/Features/<UseCase>/`: endpoint, handler, validator, mapping (Users: `src/Core/Users/Users/<UseCase>/`)
- `src/Core/<Module>/Features/Shared/`: `Routes/RouteConsts.cs`, `Errors/<Module>Errors.cs`, shared requests and responses
- `src/Core/{Carriers,Stocks}/InternalApi/`: `ICarrierModuleApi`, `IStockModuleApi`, the only way other modules call them
- `src/Core/<Module>/<Module>MiddlewareConfigurator.cs` + `Tracing/`: per-module middleware, found by assembly scan
- `src/Domain/<Module>/`: entities, value objects, enums, `Policies/` (permission names)
- `src/Infrastructure/<Module>/Database/`: `<Module>DbContext`, `Mapping/` (EF configurations), `Migrations/`
- `src/Infrastructure/<Module>/Policies/`: `<Module>PolicyFactory` registers the module's policies
- `src/WebApi.Host/`: `Program.cs`, `Seeding/` (roles, users, sample data), `api_requests/*.http`
- `src/AppHost/`: Aspire (PostgreSQL + host). `src/Common/`: endpoint, handler, Result, error handling and DI building blocks
- Tests: `src/Tests/Tests.Unit` (handlers, entities, events), `src/Tests/Tests.Integration` (HTTP + real database),
  `src/Common/Modules.Common.Tests.Architecture` (dependency rules), `src/Common/Modules.Common.Result.Tests.Unit`

## Commands (from the repo root)
- Build: `dotnet build src/NetProjectTemplate.slnx -warnaserror`
- All tests, Docker must be running: `dotnet test src/NetProjectTemplate.slnx`
- Unit tests only, no Docker: `dotnet test src/Tests/Tests.Unit`
- Run with Aspire, Docker must be running: `dotnet run --project src/AppHost`
- Migration (needs the `dotnet-ef` tool; swap `Shipments` in both places; DbContexts: Carriers, Shipments, Stocks, Users):
  `dotnet ef migrations add <Name> --project src/Infrastructure --startup-project src/WebApi.Host --context ShipmentsDbContext --output-dir Shipments/Database/Migrations`

## Conventions
- New feature: copy `src/Core/Shipments/Features/CreateShipment/` (`.Endpoint.cs`, `.Handler.cs`, `.Validator.cs`, `.Mapping.cs`).
- Endpoint: `public class ... : IApiEndpoint`, request record (if any) in the same file, route from `RouteConsts`, found by scan.
- Endpoint flow: `IValidator<TRequest>` → `Results.ValidationProblem(...)`; call the handler; on error `response.Errors.ToProblem()`.
- Handler: `internal interface I<UseCase>Handler : IHandler` + `internal sealed class <UseCase>Handler`, returns `Result<T>`.
- Business errors are `Error` values from `<Module>Errors` with code `"<Module>.<Name>"`. Never throw for them.
- Unhandled exceptions go to `GlobalExceptionHandler`: logged once, generic 500 ProblemDetails with `traceId`.
- Validators are `public`: `AddValidatorsFromAssembly` in `AddCore` skips internal ones.
- Every endpoint except login, register and refresh: `.RequireAuthorization(<Module>PolicyConsts.<X>Policy)`; names `"<module>:<action>"`.
- New permission: add it to `<Module>PolicyConsts`, the module's `PolicyFactory`, and grant it in `UserSeedService`.
- Another user's shipment returns 404 (`ShipmentErrors.NotFound`); `shipments:read-all` (Admin, Manager) sees all.
- Check-then-insert on a unique value: back it with a unique index and catch `DbUpdateException` with
  `IsUniqueConstraintViolation()` to return the same 409 error (see `CreateCarrier`, `CreateStock`).
- Data: inject the module's `DbContext` into the handler. Mapping by hand: `<UseCase>.Mapping.cs` or a private `MapToResponse`.
- Migrations and seeding run at startup only in Development (`src/WebApi.Host/Program.cs`).

## Do not
- Add MediatR, AutoMapper, repository classes or controllers (none are used).
- Add a message bus without asking; if MassTransit is ever added, it stays on v8.
- Use another module's `DbContext` or `Features` types; call its `InternalApi` interface.
- Edit a migration that is already committed; add a new one.
- Log whole entities (`{@Shipment}`): log ids, not receiver emails or addresses.

## Testing
- Names: `<Subject>_Should<Result>_When<Condition>`, e.g. `CreateShipment_ShouldSucceed_WhenRequestIsValid`.
- New endpoint: integration tests in `src/Tests/Tests.Integration/Tests/<UseCase>/` for 200, the main error, 401 and 403.
- Integration tests share one PostgreSQL container (`[Collection("ShippingTests")]`), call `ResetDatabaseAsync()`
  in `DisposeAsync`, and log in as the seeded admin, manager or customer through `BaseTest`.

## Gotchas
- A scaffolded migration builds as generated: `src/.editorconfig` treats `**/Migrations/*.cs` as generated code.
  Don't hand-edit it, don't add suppressions.
- `ShipmentCreatedEvent` handlers run after `SaveChanges` (no outbox): a failing handler returns 500, but the
  shipment is already committed.
- Respawn resets only the `carriers`, `shipments` and `stocks` schemas: users persist between integration tests,
  so register new users with unique emails.
- Integration tests run the host in Development, so startup migrations and seeding run against the test database.
- `OTEL_SERVICE_NAME` must be configured (`appsettings.json`); the host throws at startup without it.

## More
- Repeated tasks: skills in `.claude/skills/`.
- Changes to auth, permissions or user-filtered queries: run a security review (`/security-review` in Claude Code).
