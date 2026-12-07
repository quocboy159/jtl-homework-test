# What AGENTS.md must state for the three templates

The vertical-slices, modular-monolith and microservices templates share one domain (Users, Shipments,
Carriers, Stocks) and one set of building blocks. If the repo still matches a template, these are the
facts its AGENTS.md needs. Re-check every path with `ls` first: teams rename projects.
Checked against the templates in Nov 2026 (.NET 10).

Current copies of the templates already ship `AGENTS.md` and a `CLAUDE.md` with `@AGENTS.md` at the repo
root, and `.gitignore` ignores `CLAUDE.local.md` and `.claude/settings.local.json`. Treat them as an
existing AGENTS.md: check each line against the code and update what changed; don't regenerate.

## Shared by all three

Conventions (seen in every module, safe to state):
- Endpoint: a class implementing `IApiEndpoint` (`MapEndpoint(WebApplication app)`), request record in the
  same file, registered by assembly scan (`RegisterApiEndpointsFromAssemblyContaining`).
- Endpoint flow: `IValidator<TRequest>` in the endpoint → `Results.ValidationProblem(validationResult.ToDictionary())`;
  call the handler; on error `response.Errors.ToProblem()`; else `Results.Ok(...)`.
- Handler: `internal interface I<UseCase>Handler : IHandler` + `internal sealed class <UseCase>Handler`,
  `HandleAsync(..., CancellationToken)`, returns `Result<T>`; registered by `RegisterHandlersFromAssemblyContaining`.
  Handlers DO have interfaces; don't write "no interfaces".
- Errors: `internal static class <Module>Errors` (`Features/Shared/Errors/`; Users keeps `UserErrors` in its
  Domain project), codes `"<Module>.<Name>"` built from an `ErrorPrefix` constant.
- Validators: `public class <Request>Validator : AbstractValidator<T>`; `AddValidatorsFromAssembly` skips internal ones.
- Routes: `internal static class RouteConsts` in `Features/Shared/Routes/`.
- Auth: `.RequireAuthorization(<Module>PolicyConsts.<X>Policy)`; names `"<module>:<action>"`; policies registered
  by a per-module `IPolicyFactory`; roles get permissions as claims in the user seeder.
- Ownership: `Shipment.CreatedByUserId` is set from the caller's claims on create. GET shipment by number:
  `shipments:read-all` (Admin, Manager) sees any shipment, everyone else only their own; another user's
  shipment returns **404**. Status changes stay on the update policy (Admin, Manager).
- Data: the module's DbContext injected into handlers; manual mapping in `<UseCase>.Mapping.cs` or a
  private `MapToResponse`. No MediatR, AutoMapper or repositories in the packages.
- Test names: `<UseCase>_Should<Result>_When<Condition>`. Unit tests use NSubstitute.

Migrations: `src/.editorconfig` has a `[**/Migrations/*.cs]` section (`generated_code = true`; IDE0161,
MA0051, S4581, CA1861 and S1186 set to `none`), so a scaffolded migration, even an empty probe, builds as
generated (under `-warnaserror` in vertical-slices and modular-monolith). AGENTS.md says that in one line:
no manual fixes, no suppressions. Older copies of the templates lack the section: there, in
vertical-slices and modular-monolith, `dotnet ef migrations add` writes a block namespace and the build
fails on IDE0161 (an empty probe also on S1186, empty method). Convert the new `<timestamp>_<Name>.cs`
to `namespace X;` there; leave `.Designer.cs` and the snapshot as generated.

In-process events (vertical-slices, modular-monolith): `IEventPublisher` runs the handlers after
`SaveChanges`, with no outbox. A failing handler throws (`AggregateException`), so the request returns 500
while the saved data stays committed. Older copies swallowed handler errors and returned 200.

Never copy into AGENTS.md: the JWT key, issuer and audience, connection strings, the Seq API key and OTLP
endpoints from `appsettings.json`, or the seeded users' passwords. Name the seeder file instead.

## vertical-slices

- Solution: `src/NetProjectTemplate.slnx`. `TreatWarningsAsErrors` is on; `-warnaserror` passes.
- One project per layer, one folder per module inside each: `src/Core/<Module>/Features/<UseCase>/`
  (Users: `src/Core/Users/Users/<UseCase>/`), `src/Domain/<Module>/`, `src/Infrastructure/<Module>/Database/`.
- Cross-module calls: `src/Core/<Module>/InternalApi/I<Module>ModuleApi` (no PublicApi projects here).
- Four DbContexts in one Infrastructure project, so `--context` is required:
  `dotnet ef migrations add <Name> --project src/Infrastructure --startup-project src/WebApi.Host --context <Module>DbContext --output-dir <Module>/Database/Migrations`
- Tests: `src/Tests/Tests.Unit`, `src/Tests/Tests.Integration` (Docker), `src/Common/Modules.Common.Tests.Architecture`,
  `src/Common/Modules.Common.Result.Tests.Unit`.
- Run: `dotnet run --project src/AppHost` (Docker). Host: `src/WebApi.Host`.
- Full example: `examples/vertical-slices.AGENTS.md`.

## modular-monolith

- Solution: `src/ModularMonolithTemplate.sln` (`.sln`, not `.slnx`). `TreatWarningsAsErrors` is on.
- Per module `src/<Module>/`: `Modules.<Module>.Domain`, `.Features` (endpoints, handlers, validators; there
  is no `Core` project), `.Infrastructure` (DbContext, `Database/Mapping`, `Database/Migrations`, policy
  factory), `.PublicApi` (Carriers and Stocks only). Users features: `Modules.Users.Features/Users/<UseCase>/`.
- Shared: `src/Common/Modules.Common.{API,Application,Domain,Infrastructure}`. Host: `src/ModularMonolith.Host`
  (Program.cs, seeding). Aspire: `src/ModularMonolithTemplate.AppHost`.
- Cross-module: only through another module's `PublicApi` interface (`IStockModuleApi`, `ICarrierModuleApi`),
  implemented in that module's `Features/InternalApi/`. In-process events: `ShipmentCreatedEvent` with
  `IEventHandler<T>` in `Features/CreateShipment/Events/`. `Modules.Common.Tests.Architecture` enforces the boundaries.
- One DbContext and schema per module. The host registers all four, so pass `--context`:
  `dotnet ef migrations add <Name> --project src/Shipments/Modules.Shipments.Infrastructure --startup-project src/ModularMonolith.Host --context ShipmentsDbContext --output-dir Database/Migrations`
- Tests: `src/Shipments/Modules.Shipments.Tests.Unit`, `src/Shipments/Modules.Shipments.Tests.Integration`
  (HTTP tests for all modules, Docker), `src/Common/Modules.Common.Tests.Architecture`,
  `src/Common/Modules.Common.Result.Tests.Unit`.
- Migrations and seeding run at startup in Development only; the integration test host runs in
  Development too, so it migrates and seeds the test database.
- Run: `dotnet run --project src/ModularMonolithTemplate.AppHost` (Docker).

## microservices

- Solution: `src/Microservices.slnx`. `Directory.Build.props` does NOT set `TreatWarningsAsErrors`, and a
  clean `dotnet build src/Microservices.slnx -warnaserror --no-incremental` fails (about 40 analyzer
  warnings in Nov 2026). Write the plain build plus "add no new warnings", unless the team fixed them.
- Per service `src/<Area>/`: `<X>Service.Domain`, `.Features`, `.Infrastructure`, `.Host`, `.PublicApi`
  (Shipments, Stocks: event and request contracts), `.Tests.Unit` (not in Users), `.Tests.Integration`
  (X = Carrier, Shipment, Stock, User). The Customer role also has `stocks:read`: Shipments forwards the
  caller's token to the stock check. Gateway: `src/Shipping.Gateway.Host` (YARP, routes in
  `appsettings.json` `ReverseProxy`). Aspire: `src/Microservices.AppHost`.
- Between services: HTTP with Refit (Shipments → Stocks, `Features/CreateShipment/External/`, forwards the
  caller's JWT) and MassTransit over RabbitMQ (`IPublishEndpoint` in handlers, consumers in
  `<X>Service.Features/Events/`, idempotent by `OrderId`). Never reference another service's projects except
  its `PublicApi`.
- Carriers uses MongoDB through `MongoDB.Driver` (`CarriersDbContext` wraps `IMongoClient`, indexes in
  `CarriersIndexService`): no EF migrations. This is the place for a nested `src/Carriers/AGENTS.md`.
- EF migrations per service (Shipments, Stocks, Users):
  `dotnet ef migrations add <Name> --project src/Shipments/ShipmentService.Infrastructure --startup-project src/Shipments/ShipmentService.Host --context ShipmentsDbContext --output-dir Database/Migrations`
- Tests: integration fixtures start PostgreSQL, MongoDB and RabbitMQ containers (Docker), run the host
  in Production, apply migrations themselves, seed nothing, and mint their own JWTs. Assertions use
  Shouldly. `src/TESTING.md` holds the coverage matrix: point to it, don't copy it.
- Run: `dotnet run --project src/Microservices.AppHost` (Docker).

## Known template issues (don't document as conventions)

- Fixtures use the `postgres:latest` image tag.
- Placeholder secrets in `appsettings.json` (JWT key, Seq API key). Never copy them.
