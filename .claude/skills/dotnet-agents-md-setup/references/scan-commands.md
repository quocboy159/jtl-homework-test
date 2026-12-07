# Scan commands

Run from the repo root. `rg` skips `bin/`, `obj/` and gitignored files. Without `rg`, use
`grep -rnE "<pattern>" --include="*.cs" --exclude-dir=bin --exclude-dir=obj .` with the same pattern.
Every hit is a lead: open the file and confirm before you write a rule.

## Solution, SDK, target framework

```bash
ls *.sln *.slnx src/*.sln src/*.slnx 2>/dev/null          # which solution file, .sln or .slnx
dotnet sln src/App.slnx list                              # projects in it (works for .sln and .slnx)
cat global.json src/global.json 2>/dev/null               # pinned SDK, if any
rg -n "<TargetFramework|<LangVersion|TreatWarningsAsErrors|AnalysisMode|Nullable" -g "*.props" -g "*.csproj"
dotnet --list-sdks                                        # what will actually build it
```

- No `global.json` and several SDKs installed: the newest SDK builds the repo. Say so if it matters.
- `TreatWarningsAsErrors` already in `Directory.Build.props`: `-warnaserror` adds nothing but is harmless.

## Packages (what is used, what may be banned)

```bash
rg -n "PackageVersion Include" -g "Directory.Packages.props"
rg -n "PackageReference Include" -g "*.csproj" | rg -v "Version=" | head   # central management in use?
rg -n "MediatR|AutoMapper|Mapster|MassTransit|Wolverine|Refit|Dapper|Ardalis|ErrorOr|OneOf|FluentResults" -g "*.props" -g "*.csproj"
rg -n "Moq|NSubstitute|FakeItEasy|Shouldly|FluentAssertions|AwesomeAssertions|Testcontainers|Respawn|NetArchTest|ArchUnitNET|Bogus" -g "*.props" -g "*.csproj"
```

## Endpoints and routing

```bash
rg -l "app\.Map(Get|Post|Put|Patch|Delete)|group\.Map(Get|Post)" -g "*.cs" | head   # Minimal APIs
rg -l ": ControllerBase|\[ApiController\]" -g "*.cs" | head                         # controllers
rg -l ": Endpoint<|: EndpointWithoutRequest|ICarterModule" -g "*.cs" | head         # FastEndpoints, Carter
rg -n "interface I\w*Endpoint|void MapEndpoint\(" -g "*.cs" | head                   # own endpoint abstraction
rg -n "RegisterApiEndpoints|MapApiEndpoints|MapEndpoints\(" -g "*.cs"               # how they are registered
rg -n "class RouteConsts|const string \w*Route" -g "*.cs" | head                     # route constants
```

## Handlers and use cases

```bash
rg -n "interface I\w+Handler\b|: IHandler\b|IRequestHandler<|ICommandHandler<" -g "*.cs" | head
rg -n "RegisterHandlersFromAssembly|AddMediatR|Scan\(" -g "*.cs"                    # registration
ls src/*/Features src/*/*/Features 2>/dev/null | head -30                            # feature folders
```

Check: interface per handler or not, `internal`/`public`, `sealed`, `HandleAsync` signature, one
handler per folder.

## Results and errors

```bash
rg -n "class Result\b|record Result\b|class Result<|ErrorOr<|OneOf<" -g "*.cs" | head
rg -n "static class \w+Errors\b" -g "*.cs"
rg -n "Error\.(NotFound|Validation|Conflict|Failure)\(\"" -g "*.cs" | head           # error code format
rg -n "ToProblem\(|Results\.Problem\(|TypedResults\.Problem" -g "*.cs" | head
rg -n "UseExceptionHandler|IExceptionHandler|AddProblemDetails" -g "*.cs"
```

## Validation

```bash
rg -n "AbstractValidator<" -g "*.cs" | head                                          # public or internal?
rg -n "AddValidatorsFromAssembly" -g "*.cs"                                          # includeInternalTypes?
rg -n "IValidator<\w+> validator" -g "*.cs" | head                                   # validated in the endpoint?
rg -n "AddEndpointFilter|ValidationFilter|IPipelineBehavior" -g "*.cs"               # or in a filter/pipeline?
```

`AddValidatorsFromAssembly` registers only public validators unless `includeInternalTypes: true` is
passed. An internal validator then fails at runtime with "No service for type IValidator<...>".

## Data access and migrations

```bash
rg -n "class \w+DbContext\b" -g "*.cs"                                              # how many, which projects
rg -n "AddDbContext<|AddDbContextPool<|UseNpgsql|UseSqlServer|UseSqlite|MongoClient" -g "*.cs"
rg -n "interface I\w+Repository|class \w+Repository\b" -g "*.cs" | head              # repositories really used?
find . -path "*/Migrations/*ModelSnapshot.cs" -not -path "*/bin/*" -not -path "*/obj/*"   # migration folder per DbContext
rg -n "MigrateAsync\(|Database\.Migrate\(" -g "*.cs"                                 # when migrations apply
rg -n "IsDevelopment\(\)" -g "Program.cs"
dotnet ef --version                                                                  # tool installed?
```

- Migration folder = the folder of the `*ModelSnapshot.cs` for that DbContext. Use it as `--output-dir`
  (relative to the `--project` folder).
- Several DbContexts registered in the startup project: every `dotnet ef` command needs `--context`.
- The startup project must reference `Microsoft.EntityFrameworkCore.Design`.

## Authorization

```bash
rg -n "RequireAuthorization\(|\[Authorize|AllowAnonymous" -g "*.cs" | head
rg -n "class \w*Policy\w*Con(st|sts|stants)\b" -g "*.cs"
rg -n "const string \w+ = \"\w+:\w+\"" -g "*.cs" | head                             # "resource:action" names
rg -n "IPolicyFactory|AddAuthorization\(|AddPolicy\(" -g "*.cs" | head
```

## Module and service boundaries

```bash
ls -d src/*/*.PublicApi src/*.PublicApi 2>/dev/null
rg -n "<ProjectReference" -g "*.csproj" | rg -v "Common|Tests"                        # who references whom
rg -n "NotHaveDependencyOn|HaveDependencyOn" -g "*.cs" | head                         # architecture tests
rg -n "IPublishEndpoint|IConsumer<|IEventPublisher|INotification\b" -g "*.cs" | head   # events, messaging
```

## Tests

```bash
rg -n "\[Fact\]|\[Theory\]|\[Test\]|\[TestMethod\]" -g "*.cs" -c | head
rg -n "public async Task \w+_\w+|public void \w+_\w+" -g "*Tests.cs" | head -15      # naming pattern
rg -n "WebApplicationFactory<|PostgreSqlBuilder|MsSqlBuilder|MongoDbBuilder|RabbitMqBuilder" -g "*.cs"
rg -n "UseEnvironment|ASPNETCORE_ENVIRONMENT|UseSetting\(" -g "*.cs" | head           # test host environment
rg -n "CollectionDefinition|ICollectionFixture|IClassFixture" -g "*.cs" | head
```

## Run

```bash
ls src/*AppHost* src/*/*AppHost* 2>/dev/null              # Aspire
ls docker-compose*.yml src/docker-compose*.yml 2>/dev/null
rg -n "applicationUrl|ASPNETCORE_ENVIRONMENT" -g "launchSettings.json"
```

## Existing agent files and git

```bash
ls AGENTS.md CLAUDE.md CLAUDE.local.md .claude/CLAUDE.md .github/copilot-instructions.md .cursorrules 2>/dev/null
ls .github/instructions .cursor/rules .claude/skills 2>/dev/null
find . -name AGENTS.md -not -path "./node_modules/*"
git check-ignore -v .claude/skills/x/SKILL.md            # prints a rule if .claude is ignored
```
