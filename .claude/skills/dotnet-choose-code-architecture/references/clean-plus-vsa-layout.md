# Clean Architecture + Vertical Slices: the layout

Use this to describe the chosen layout in the ADR. Don't create these projects from the decision skill;
the next workflow skill (`dotnet-add-feature`) does that.

## Default layout

```text
src/
  Shipping.Domain/              entities, value objects, enums, domain errors, domain services
    Shipments/  Carriers/  Stocks/
  Shipping.Infrastructure/      DbContext, EF Core configurations, migrations, external clients
    Shipments/Database/  Carriers/Database/  Carriers/Integrations/
  Shipping.Features/            one folder per use case, grouped by business area
    Shipments/
      Features/
        CreateShipment/
          CreateShipment.Endpoint.cs     request/response records + Minimal API endpoint
          CreateShipment.Handler.cs      the use case
          CreateShipment.Validator.cs    FluentValidation rules
          CreateShipment.Mapping.cs      manual mapping extension methods
          Events/                        events this slice raises and their handlers (optional)
        CancelShipment/  DispatchShipment/  GetShipmentByNumber/
        Shared/                          errors, shared responses, route constants for this area
  Shipping.Host/                Program.cs, composition root, registration by assembly scanning
tests/
  Shipping.Tests.Unit/          domain rules, no database
  Shipping.Tests.Integration/   endpoints against a real database in a container
  Shipping.Tests.Architecture/  dependency direction checks
```

Names vary (`Core`, `Application`, `Features` for the slice project); the shape is what matters.

## Dependency direction

```text
Domain  <-  Infrastructure  <-  Features  <-  Host
```

Rules:
- Domain references nothing app-specific: no EF Core, no ASP.NET Core, no Infrastructure, no Features.
- Infrastructure references Domain (it maps entities). It never references Features or Host.
- Features references Domain and Infrastructure (handlers use the DbContext). Host composes everything.
- Enforce the arrows with architecture tests (NetArchTest or similar) that fail the build.
- Using the DbContext in handlers breaks strict Clean Architecture inversion on purpose. Write that in the ADR.

## Slice anatomy

- **Endpoint:** maps the route, validates the request, calls the handler, maps the result to an HTTP
  response (Problem Details for errors). No business logic.
- **Handler:** one class per use case. Loads entities with the DbContext, calls entity methods, saves,
  returns a result value for expected errors instead of throwing. Publishes events after the save.
- **Validator:** input shape only (required fields, formats, ranges). Business rules are not validation.
- **Mapping:** static extension methods. No mapping library.
- **Simple CRUD slice:** may skip the handler and use the DbContext in the endpoint. Mixing both kinds of slice
  in one app is fine; the endpoint, error and test conventions stay the same.
- **Handler interfaces:** follow the repo. Some layouts give each handler an interface for registration by
  scanning; a marker interface on the class works too. Don't add interfaces only to mock.

## Where code goes

| Code | Home |
|---|---|
| State transition, price calculation, invariant | Domain: entity method, value object or domain service |
| Request/response DTO | The slice. Don't share DTOs between slices even if they look the same today |
| Query reused by 3+ slices | `IQueryable` extension method; a specification for dynamic filter combinations |
| Route constants, area errors, shared response shape | The area's `Shared/` folder |
| Email, blob storage, clock, carrier API client | Infrastructure, behind a small interface |
| Cross-cutting (logging, exception handling, auth) | Middleware, endpoint filters, the host |
| Another module's data | That module's public contract, never its tables or handlers |
| Workflow steps (`CreateInvoice`, `ProcessOrder`) | Their own slice; share capabilities, not workflows |

Rules:
- Duplicate mapping, small queries and DTOs freely. Never duplicate a business rule.
- Extract shared code on the third occurrence that changed for the same reason, not on visual similarity.
- No base handler classes. Inject small services instead; inheritance hides coupling between slices.
- A repository is the last resort for a few heavy queries (complex include graphs reused widely). Record it.

## Lean single-project layout (small apps and prototypes)

```text
src/
  Shipping.Api/
    Program.cs
    Entities/        entities; behavior methods as soon as a rule appears
    Database/        DbContext, configurations, migrations
    Features/
      Carriers/CreateCarrier/       CreateCarrier.Endpoint.cs (DbContext inline), CreateCarrier.Validator.cs
      Shipments/CreateShipment/     endpoint, handler, validator, mapping
      Shared/                       error-to-HTTP mapping, route constants
tests/
  Shipping.Api.Tests.Integration/
```

Rules:
- Folders mirror the future projects: `Entities/` becomes Domain, `Database/` becomes Infrastructure.
- `Entities/` never uses types from `Features/` or `Database/`. Keep that true now and the split stays cheap.
- A rule needed by 2 slices goes on the entity, not into a static helper in `Features/Shared/`.
- Same chassis as the full layout: one error shape, one validation approach, integration tests.

Split into Domain + Infrastructure projects when any trigger fires:
1. A business rule is needed by 2+ slices.
2. A second integration besides the database appears, or one integration is used by 3+ slices.
3. The team grows past 3 developers, or a second team commits to the code.
4. The prototype gets a production date or a multi-year life.
5. The app becomes one module of a modular monolith.

How the split goes: move `Entities/` into a Domain project and `Database/` plus integrations into an
Infrastructure project, fix namespaces and project references, add architecture tests, run the
integration tests. No behavior changes. If `Entities/` stayed clean, this is small; if entities reach into
features, untangle that first.

## Templates

- **vertical-slices template:** already this layout for one deployable: `Domain`, `Infrastructure`, a `Core`
  project with `<Area>/Features/<UseCase>/` folders, `WebApi.Host`, shared `Common` projects, unit,
  integration and architecture tests. Each area has its own DbContext and database schema. If the repo was
  cloned from it, the default needs no restructure; record it in the ADR.
- **modular-monolith template:** the same split per module: `Modules.<Name>.Domain`, `.Features`,
  `.Infrastructure`, and `.PublicApi` for the contract other modules call.
