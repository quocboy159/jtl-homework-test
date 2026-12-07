# The free modular monolith template

Checked on the free ModularMonolith template on .NET 10 (SDK 10.0.401). If the repo changed since it
was generated, trust the repo, and use these facts only to know where to look. `examples/architecture.md` is the full
output of this skill for the template.

## Layout

```
ModularMonolith.slnx
global.json                              SDK 10.0.100, rollForward latestFeature
AGENTS.md, CLAUDE.md                     agent instructions; .claude/skills/ holds the free skills
docker-compose.yml                       postgres:17 only
ModularMonolith.Host/                    Program.cs, Extensions/HostDiExtensions.cs, Seeding/SeedService.cs, _requests/*.http
Common/Modules.Common.Features/          ToProblem() for ErrorOr errors
Shipments/Modules.Shipments.{Domain,Infrastructure,Features}       no PublicApi
Stocks/Modules.Stocks.{Domain,Infrastructure,Features,PublicApi}   no endpoints
Carriers/Modules.Carriers.{Domain,Infrastructure,Features,PublicApi} no endpoints
```

## What the skill finds there

| Topic | Where | Fact |
|---|---|---|
| Style | project names, `PublicApi` projects, `DbConsts.cs` | Modular monolith; vertical slices in `Shipments/Modules.Shipments.Features/Features/<UseCase>/` |
| Endpoints | `ICarterModule` classes, `app.MapCarter()` in `Program.cs` | 3 endpoints, all in Shipments |
| Handlers | `Extensions/HandlerRegistrationExtensions.cs` | `internal interface I<UseCase>Handler : IHandler`, scanned per assembly; no MediatR |
| Validation | `*.Validators.cs` | Public FluentValidation validators, called in the endpoint |
| Results | `EndpointResultsExtensions.cs` | ErrorOr errors -> `Results.ValidationProblem` with a mapped status code |
| Cross-module | `IStockModuleApi`, `ICarrierModuleApi` | Direct calls through PublicApi; in-process `ShipmentCreatedEvent` |
| Data | `*DbContext.cs`, `DbConsts.cs` | 3 DbContexts, one PostgreSQL database, schemas `shipments`, `stocks`, `carriers`, connection string name `Postgres` |
| Startup | `Program.cs` | Migrates all 3 contexts and seeds data in every environment |
| Tests, background work | none | No test project, no hosted service |

## Commands that worked on the template

```bash
dotnet sln ModularMonolith.slnx list
bash <skill-dir>/examples/project-graph.sh ModularMonolith.slnx  # about 2 s
dotnet package list --project ModularMonolith.Host/ModularMonolith.Host.csproj
dotnet build ModularMonolith.slnx -warnaserror          # 0 warnings, 0 errors
docker compose up -d && dotnet run --project ModularMonolith.Host
```

## Sibling skills on this template

- Add a feature, entity or module: the kit skills dotnet-add-feature, dotnet-add-entity-and-migration, dotnet-add-module.
- Boundary checks between modules: dotnet-module-boundary-tests.
- Agent instructions for it: dotnet-agents-md-setup.
