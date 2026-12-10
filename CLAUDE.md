# CLAUDE.md

Work item tracker: a .NET 8 modular monolith with two modules, Users and WorkItems, built with FastEndpoints,
command and query handlers, and domain-driven design. `docs/` is the source of truth; this file is how the code is built.
A feature prompt only has to give the business content (see the last section); everything else is here.

## Stack
- .NET 8 (`net8.0`, C# 12); `global.json` pins the .NET 8 software development kit for local builds, continuous integration and the Docker image.
  FastEndpoints 8.3.0 (9.x needs net10) and FastEndpoints.Swagger.
- Entity Framework Core 8 with PostgreSQL (Npgsql 8): one database, one DbContext and one schema per module (`users`, `work_items`),
  migrations per DbContext, applied at startup (docs/adr/0002). Own `Result<T>` and `Error` in `src/Shared/WorkItemTracker.SharedKernel/Results/`.
- Tests: xunit, Shouldly, Microsoft.AspNetCore.Mvc.Testing, Microsoft.Extensions.TimeProvider.Testing, NetArchTest.Rules, Testcontainers.PostgreSql.
- Package versions only in `Directory.Packages.props`; shared settings in `Directory.Build.props` (warnings are errors, unused usings fail the build).

## Where code goes
```
src/Shared/WorkItemTracker.SharedKernel/            Entity, AggregateRoot, Result, Error, ICommand/IQuery and handlers. No business concepts.
src/Shared/WorkItemTracker.SharedKernel.Endpoints/  SendFailureAsync (Error to Problem Details), AddFailureIfAny (validators)
src/Modules/<Module>/WorkItemTracker.<Module>.Domain/          aggregate, value objects, typed identifiers, <Module>Errors, I<Aggregate>Repository
src/Modules/<Module>/WorkItemTracker.<Module>.Infrastructure/  Persistence/<Module>DbContext, <Aggregate>Configuration, <Aggregate>Repository,
                                                               Persistence/Migrations/, <Module>DbContextDesignTimeFactory, Add<Module>Infrastructure
src/Modules/<Module>/WorkItemTracker.<Module>.Features/<UseCase>/  one folder per use case (files below)
src/Modules/<Module>/WorkItemTracker.<Module>.Features/Shared/     responses used by more than one use case
src/Modules/<Module>/WorkItemTracker.<Module>.Features/<Module>Module.cs  Add<Module>Module(): lists every handler
src/Modules/Users/WorkItemTracker.Users.PublicApi/  IUsersModuleApi, the only Users type other modules may use
src/Host/WorkItemTracker.Host/Program.cs            wiring only; requests/WorkItemTracker.http calls every endpoint
tests/WorkItemTracker.<Module>.UnitTests/  Domain/, Features/ (handlers), Infrastructure/ (repositories)
tests/WorkItemTracker.IntegrationTests/    <Module>/ endpoint tests, Contract/ErrorCatalogueTests, Persistence/ (repositories, migrations),
                                           Infrastructure/ helpers (WorkItemTrackerFactory, PostgreSqlServer)
tests/WorkItemTracker.ArchitectureTests/   project references and module boundaries
```

## A use case folder (copy `Users.Features/CreateUser` or `WorkItems.Features/GetWorkItemsByAssignee`)
- `<UseCase>Request.cs`: the bound body, route or query values, plain types (`string`, `Guid`).
- `<UseCase>RequestValidator.cs`: `internal sealed`, `Validator<TRequest>`; rules call the domain factory:
  `RuleFor(r => r.Name).Custom((name, context) => context.AddFailureIfAny(WorkItemName.Create(name)));`
- Command side: `<UseCase>Command.cs` (raw input) and `<UseCase>CommandHandler.cs` implementing `ICommandHandler<TCommand, TResponse>`.
- Query side: `<UseCase>Query.cs` (typed identifiers) and `<UseCase>QueryHandler.cs` implementing `IQueryHandler<TQuery, TResponse>`.
- `<UseCase>Endpoint.cs`, `internal sealed`, `Endpoint<TRequest, TResponse>`, the handler injected through the primary constructor.
- `<Thing>Response.cs`: a `sealed record` with plain types; in `Shared/` when two use cases return it.

## Domain
- Typed identifier: `readonly record struct <Name>Id(Guid Value)` with `New()` (`Guid.NewGuid()`); the server creates every identifier.
- Value object: private constructor; `static Result<T> Create(string? value)` trims and checks the rules and returns an `Error`, never throws;
  `internal static FromDatabase(...)` skips the rules and is used only by the value converter (`InternalsVisibleTo` Infrastructure).
- Aggregate: `sealed`, inherits `AggregateRoot<TId>`, private constructor, `static Create(...)` taking value objects. Behavior lives on it.
- Errors: `public static class <Module>Errors`; code `"<Module>.<Name>"`, `ErrorType` Validation (400), NotFound (404) or Conflict (409).
  Every new code goes into the error catalogue in `docs/specification.md`: `ErrorCatalogueTests` compares the two.
- Repository: one per aggregate, write side only, only the methods a command needs (`AddAsync`, `IsUsernameTakenAsync`).
  A unique index the database enforces is turned into the module's `Error` in the repository (`UserRepository.AddAsync`: error 23505 on
  `ux_users_normalized_username` becomes `Users.UsernameTaken`); the handler's pre-check stays for the clear path.
- Persistence: `<Aggregate>Configuration` names tables, columns and indexes in snake case (`work_items`, `created_at_utc`); no foreign key
  between schemas. Stored times have microsecond precision: an aggregate cuts its times to whole microseconds (`WorkItem.Create`).

## Flow
- Command handler: build value objects, check cross-aggregate rules (uniqueness, existence through a public API), create the aggregate
  through its factory, save through the repository, return the response. Business failures are `Error` values, never exceptions.
- Query handler: read the DbContext with `AsNoTracking()`, compare typed values (`x.AssigneeId == query.AssigneeId`, never `.Value`),
  select only the needed columns, map to the response. Lists have a full order (`OrderBy(...).ThenBy(x => x.Id)`).
- Endpoint: build the command or query from the request, call the handler, then
  `if (result.IsFailure) { await HttpContext.SendFailureAsync(result.Error, ct); return; }`,
  then `Send.OkAsync`, `Send.ResponseAsync(value, 201, ct)` or `Send.CreatedAtAsync<GetXEndpoint>(new { id }, value, cancellation: ct)`.
- Time comes from the injected `TimeProvider` (`timeProvider.GetUtcNow()`), never `DateTime.UtcNow`.
- Register every new handler by hand in `Add<Module>Module()`; FastEndpoints scans only the assemblies listed in `Program.cs`.
- A new module: Domain, Infrastructure, Features projects; its own DbContext with `HasDefaultSchema` and the migrations history table
  in that schema, a design-time factory, a first migration, and `Migrate<Module>ModuleAsync()` called in `Program.cs`;
  add its Features assembly to `options.Assemblies` in `Program.cs`; add its projects to the architecture test table.

## Between modules
- Only through `<Module>.PublicApi`: an interface with plain types (`Guid`, `string`), never typed identifiers or domain types.
- The implementation (`UsersModuleApi`) is `internal sealed` in the owning module's Features project. Calls are in-process (docs/adr/0001).

## Commands (from the repository root)
- Build: `dotnet build WorkItemTracker.sln -warnaserror`
- All tests (Docker must be running; integration tests start PostgreSQL in Testcontainers): `dotnet test WorkItemTracker.sln`
- Without Docker: `dotnet test tests/WorkItemTracker.Users.UnitTests`, `dotnet test tests/WorkItemTracker.WorkItems.UnitTests`, `dotnet test tests/WorkItemTracker.ArchitectureTests`
- Coverage gate (Docker): `bash scripts/check-coverage.sh` (all tests, fails below 80% line coverage; report in `TestResults/coverage/`)
- Run: `docker compose up -d db`, then `dotnet run --project src/Host/WorkItemTracker.Host` (Development; it migrates both schemas at startup),
  then `/swagger` or `requests/WorkItemTracker.http`.
- New migration (`dotnet tool restore` once), never edit a generated one:
  `dotnet ef migrations add <Name> --project src/Modules/Users/WorkItemTracker.Users.Infrastructure --context UsersDbContext --output-dir Persistence/Migrations`
  `dotnet ef migrations add <Name> --project src/Modules/WorkItems/WorkItemTracker.WorkItems.Infrastructure --context WorkItemsDbContext --output-dir Persistence/Migrations`

## Tests
- Names `Method_Scenario_ExpectedResult`, Shouldly. Theories for boundary values (shortest, longest, one past each).
- Arrange-act-assert, each part marked with a `// Arrange`, `// Act` or `// Assert` comment and a blank line between them.
  Leave out `// Arrange` when there is nothing to set up; one call under test per `// Act`; write `// Act and assert`
  when the call is the check (`ModuleBoundaryTests.AssertNoDependency`). Shared setup goes in fields or private helpers.
- Handler tests: `TestDatabase` (a fresh InMemory DbContext per test) and hand-written fakes such as `FakeUsersModuleApi`; no mocking library.
- Integration tests: `IClassFixture<WorkItemTrackerFactory>`: one PostgreSQL container per run, one database per test class,
  migrated by host startup; tests in a class share data, so each test uses its own username (`"list.ties"`). Helpers `client.CreateUserAsync(...)`, `response.ShouldBeProblemAsync(status)`,
  `problem.Errors()`. Swap time with `FakeTimeProvider` through `ConfigureTestServices`.
- Every acceptance criterion in `docs/specification.md` section 8 names its test; a new endpoint adds rows there.
- Line coverage of the service's own assemblies stays at 80% or more: run `bash scripts/check-coverage.sh` before
  every commit; continuous integration runs the same script and fails below 80%. Cover new code with tests that
  check behavior; tests written only to touch lines do not count.

## Do not
- No MediatR, AutoMapper, FluentAssertions, Moq or NSubstitute. No mediator: endpoints inject handlers.
- WorkItems must not reference `Users.Domain`, `Users.Infrastructure` or `Users.Features`; Domain projects never reference FastEndpoints, Entity Framework Core or Npgsql; only Infrastructure projects use Npgsql.
- No business logic in endpoints or validators beyond calling the domain factories.
- No `NoWarn`, `#pragma` or severity downgrade to get a green build. The one exception, approved by the human: `.editorconfig` turns analyzers
  (IDE0005 by name) off for generated `**/Migrations/*.cs`; do not widen or remove it.
- Do not lower the coverage minimum, widen the exclusions in `coverage.runsettings` or add `[ExcludeFromCodeCoverage]` to pass the gate.

## Gotchas
- FastEndpoints has its own `ICommandHandler`: alias ours at the top of the endpoint
  (`using CreateUserHandler = WorkItemTracker.SharedKernel.Messaging.ICommandHandler<...>;`). It also has `ValidationContext`: use `AddFailureIfAny`.
- `Endpoint.Send` is protected in 8.3.0; shared helpers use `HttpResponse.SendErrorsAsync`.
- Handler tests use InMemory, which ignores unique indexes and schemas: database behavior is tested in the integration tests against
  PostgreSQL (23505 in `Persistence/UserRepositoryTests` and `Users/UsersEndpointsTests`; ordering and precision in `WorkItems/ListWorkItemsEndpointTests`).
- After a model change, add a migration: `Model_ComparedWithSnapshot_HasNoChangesMissingFromMigrations` fails otherwise.
- Npgsql is `PrivateAssets="compile"` in the Infrastructure projects, so Features and the host cannot compile against it.
- A GET sent with a JSON content type and an empty body returns 400: FastEndpoints tries to read the body.
- `FakeTimeProvider.SetUtcNow` cannot move backwards; use `AdjustTime`.
- NetArchTest passes on a filter that matches no type: keep the guard test in `ModuleBoundaryTests`.

## Skills (load before the matching work; project skills are in `.claude/skills/`, the rest are user level)
| Work | Skill |
|---|---|
| Aggregates, value objects, factories, invariants | `ddd` |
| Typed identifiers and their value converters (`Guid.NewGuid`, not `CreateVersion7`, on .NET 8) | `dotnet-strongly-typed-ids` |
| Handlers injected into endpoints, registration, no mediator | `dotnet-remove-mediatr` |
| A new question between modules | `dotnet-choose-communication-style` (record the answer in `docs/adr/`) |
| Tests: arrange-act-assert, theories, names | `csharp-xunit` |
| Async, cancellation tokens, sealed types, nullable | `csharp-async`, `dotnet-best-practices` |
| Package versions, `Directory.Build.props` | `dotnet-central-package-management` |
| The read-only review after a slice | `dotnet-clean-code-review` with `docs/reviewer.md` |
| Changes to this file | `dotnet-agents-md-setup` |

## Workflow
- Docs first: change `docs/specification.md` (routes, codes, criteria) before the code, and get approval.
- One vertical slice at a time: build, focused tests, then a read-only review in a separate session whose prompt begins
  "Follow docs/reviewer.md exactly" (the reviewer loads the `dotnet-clean-code-review` skill in review mode).
  Show the findings to the human before fixing anything.
- Load the skill named for the step in `docs/plan.md` section 6 (skills in `.claude/skills/`) before writing that step's code.
- After each step update `docs/progress.md` (status, test run, findings, differences from the plan). Then `/security-review`.
- Prose in docs, README and `ai-journey/` has no abbreviations ("identifier", not "ID"); "AI" is the one exception. Code names stay.

## What a feature prompt must supply
1. The entity or value: its fields, and the rules for each (length, characters, required, uniqueness).
2. Each endpoint: method, route, request fields, success status and body.
3. Each failure: status (400, 404, 409) and error code `"<Module>.<Name>"` with its message.
4. Which module owns it, and any question it asks another module.
Everything else (folders, names, handler shape, tests, registration) follows this file.
