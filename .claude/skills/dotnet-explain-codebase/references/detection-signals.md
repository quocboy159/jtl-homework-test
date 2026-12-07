# Detection signals

Run from the repo root. Commands use `grep` so they work without extra tools; `rg` with the same
pattern is faster where installed. Every hit is a lead: open the file before you write a claim.

```bash
g() { grep -rnE --include='*.cs' --exclude-dir=bin --exclude-dir=obj --exclude-dir=node_modules "$@"; }   # bash and zsh
```

## Architecture style

Name the style only when two or more signals agree. Mixed styles are normal: say "modular monolith
with vertical slices inside modules", not one label.

| Style | Signals (need 2+) |
|---|---|
| Layered / Clean Architecture | Projects named `*.Domain`, `*.Application`, `*.Infrastructure`, `*.Api`/`*.Web`; Application references Domain only; `I*Repository` interfaces in Application, implemented in Infrastructure |
| Vertical slices | `Features/<UseCase>/` folders holding endpoint + handler + validator; one file set per use case; few shared services |
| Modular monolith | One web host; several `Modules.<Name>.*` (or `<Name>.Module`) project groups; `*.PublicApi`/`*.Contracts` projects; one DbContext or schema per module; architecture tests on module references |
| Microservices | Several projects with their own `Program.cs` and `WebApplication.CreateBuilder`; a gateway (YARP `AddReverseProxy`, Ocelot); a broker between them; one Dockerfile per service; an Aspire AppHost with several `AddProject` |
| Controllers MVC | `: ControllerBase`, `[ApiController]`, `Controllers/` folders, `MapControllers()` |

```bash
dotnet sln <sln> list                                                        # project names and groups
g "interface I\w+Repository" .                                              # repositories
find . -type d -path "*/Features/*" -not -path "*/bin*" -not -path "*/obj*" | head -30
find . -type d \( -name "*.PublicApi" -o -name "*.Contracts" \) -not -path "*/bin/*" -not -path "*/obj/*"
g "HasDefaultSchema\(" .                                                     # schema per module
g -l "WebApplication.CreateBuilder|Host.CreateApplicationBuilder" .         # hosts
g "AddReverseProxy|AddOcelot|AddProject<" .                                 # gateway, Aspire
g -l "ControllerBase|\[ApiController\]" .                                    # controllers
```

Rules:
- Count hosts first. One host with many modules is a monolith even when folders say "services".
- Project names lie. A project called `Application` that references `Infrastructure` is not Clean
  Architecture; write what the references show.
- A worker project (`BackgroundService` host) next to an API is still one system; list it as a host.

## Endpoints and request pipeline

```bash
g "app\.Map(Get|Post|Put|Patch|Delete|Group)\(|\.Map(Get|Post|Put|Patch|Delete)\(" . | head
g -l "ICarterModule|: Endpoint<|EndpointWithoutRequest|ControllerBase" . | head
g "MapCarter\(|MapControllers\(|UseFastEndpoints\(|MapEndpoints\(|MapGraphQL\(|MapGrpcService<|MapHub<" .
g "app\.Use[A-Z]\w*\(" .                          # middleware, in file order
```

## Handlers and validation

```bash
g "IRequestHandler<|INotificationHandler<|ICommandHandler<|: IHandler\b|IEventHandler<" . | head
g "AddMediatR|AddWolverine|RegisterHandlersFromAssembly|Scrutor|\.Scan\(" .
g "AbstractValidator<|AddValidatorsFromAssembly|AddFluentValidationAutoValidation|IEndpointFilter" . | head
```

## How modules or services talk

| Mechanism | Signals |
|---|---|
| Direct call through a contract | `I*ModuleApi`, `I*Api` interfaces in `*.PublicApi` / `*.Contracts`, injected in another module |
| In-process events | `INotification` + `IPublisher` (MediatR), own `IEventPublisher`, domain events dispatched in `SaveChangesAsync` |
| Messaging | `IPublishEndpoint`, `IConsumer<` (MassTransit); `IMessageBus`, `Handle(` with Wolverine; `DaprClient.PublishEventAsync`; `ServiceBusClient`, `IProducer<` (Kafka) |
| Outbox | `AddEntityFrameworkOutbox`, `UseEntityFrameworkOutbox`, `OutboxMessage` entity, a polling `BackgroundService` |
| HTTP | `AddHttpClient<`, Refit `RestService`/`AddRefitClient`, typed clients, `BaseAddress` from config |
| gRPC | `.proto` files, `AddGrpcClient<`, `MapGrpcService<` |
| Shared database | Two modules' DbContexts mapping the same table, or a query joining another module's schema |

```bash
g "IPublishEndpoint|IConsumer<|IMessageBus|PublishEventAsync|ServiceBusClient|IProducer<" . | head
g "AddHttpClient|AddRefitClient|AddGrpcClient" . | head
find . -name "*.proto" -not -path "*/bin/*" -not -path "*/obj/*"
```

Rules:
- Record whether events run in the same request (in-process) or later (broker, outbox). It decides
  what happens when a handler fails; check it by reading the publisher, or by running the request.
- An interface in a contract project proves the contract; find the implementation and the callers.

## Data stores

```bash
g "class \w+DbContext\b|AddDbContext(Pool)?<|AddNpgsqlDataSource|UseNpgsql|UseSqlServer|UseSqlite|UseCosmos|MongoClient|AddStackExchangeRedisCache|IConnectionMultiplexer" .
find . -name "*ModelSnapshot.cs" -not -path "*/bin/*" -not -path "*/obj/*"
g "MigrateAsync\(|Database\.Migrate\(|EnsureCreated" .
g "GetConnectionString\(\"|ConnectionStrings:" .                  # connection string NAMES
```

## Configuration and external dependencies

```bash
find . -maxdepth 3 \( -name "docker-compose*.y*ml" -o -name "compose*.y*ml" \) -not -path "*/node_modules/*"
find . -name "appsettings*.json" -not -path "*/bin/*" -not -path "*/obj/*"
jq -r 'paths(scalars) | join(":")' path/to/appsettings.json         # keys only, no values
g "Configure<\w+>\(|BindConfiguration\(|GetSection\(\"|AddOptions<" . | head
grep -rn "UserSecretsId" --include='*.csproj' .
find . \( -name "*.AppHost.csproj" -o -name "Dockerfile*" \) -not -path "*/bin/*" -not -path "*/obj/*"
```

Never print values: keys and connection string names only. Without `jq`, read the file and write
only the key paths.

## Background work

```bash
g ": BackgroundService|: IHostedService|AddHostedService<|IJob\b|AddQuartz|AddHangfire|RecurringJob|TickerQ|PeriodicTimer" .
g "IConsumer<|\[Topic\(|Subscribe\(" . | head                      # message consumers are background work too
```

## Tests

```bash
dotnet sln <sln> list | grep -iE "test|spec"
g -c "\[Fact\]|\[Theory\]|\[Test\]|\[TestMethod\]" . | grep -v ":0" | head
g -l "WebApplicationFactory<|Testcontainers|PostgreSqlBuilder|MsSqlBuilder|Respawner|NetArchTest|ArchUnitNET" . | head
```

Write: test projects, framework, what each covers (unit, integration, architecture), whether Docker
is needed, the command, and how long it took if you ran it.
