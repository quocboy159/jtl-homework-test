---
name: dotnet-remove-mediatr
description: >
  Migrate a .NET solution off MediatR to plain handler classes, one feature at a time, build green
  after each step: inventory IRequest, IRequestHandler, INotification, IPipelineBehavior and IMediator
  usages, inject one handler per use case into the endpoint, register with an IHandler marker scan,
  replace behaviors with endpoint filters or Scrutor decorators, replace Publish with an
  IEventPublisher keeping MediatR semantics, drop MediatR.Contracts, verify with dotnet package list.
  USE FOR: "remove MediatR", "replace MediatR", "get rid of IMediator", "MediatR license", "MediatR
  alternative", "replace pipeline behaviors", "replace INotification", "manual handlers instead of
  MediatR", "stay on MediatR 12.5".
  DO NOT USE FOR: replacing AutoMapper (dotnet-replace-automapper), controllers to Minimal APIs
  (dotnet-controllers-to-minimal-apis), Wolverine as mediator or bus (dotnet-wolverine-messaging),
  MassTransit (dotnet-masstransit-messaging), or new features (dotnet-add-feature).
---

# Remove MediatR from a .NET Solution

Examples compile on .NET 10 (SDK 10.0.401): a Shipments/Carriers/Stocks modular monolith migrated step by
step from MediatR 12.5.0 with behaviors and a notification (`examples/before/`), build green after every
step. "Measured" means checked with probe programs against MediatR 12.5.0 and Scrutor 7.0.0.

## Check first

1. Read `AGENTS.md` / `CLAUDE.md`. Find how endpoints are written (Minimal APIs, Carter, controllers),
   the result type (ErrorOr, a custom `Result<T>`, exceptions), and how DI is registered per module.
2. Look for an existing handler without MediatR. If the repo already has one (a `*.Handler.cs`, an
   `IHandler` marker, an event publisher), copy its shape exactly. Don't add a second convention.
3. Run `examples/mediatr-inventory.sh <repo-root>` and `dotnet package list --include-transitive`.
   Fill the table in `references/inventory.md`: request, handler, callers, behaviors, notifications.
4. Ask whether removal is wanted at all. Staying on **MediatR 12.5.0** (Apache-2.0, last free version,
   works on .NET 10) is a valid choice; so is 13+ with a license. Facts: `references/licensing.md`.
5. If the repo matches the free modular monolith template layout, read `references/templates.md`.

## The license change, in one paragraph

MediatR 13.0.0 (2025-07-02) and later are dual-licensed: RPL-1.5 or commercial. The free Community edition
covers organizations under USD 5M annual revenue (under USD 10M outside capital, not government); larger
companies need a paid subscription. Without a key it logs a warning; nothing stops working. 12.5.0 and
earlier stay Apache-2.0. State this plainly; don't tell users they must migrate.

## Target shape

| MediatR | After |
|---|---|
| `CreateShipmentCommand : IRequest<ErrorOr<ShipmentResponse>>` | Gone; the handler takes `CreateShipmentRequest` |
| `CreateShipmentCommandHandler : IRequestHandler<,>` | `internal sealed class CreateShipmentHandler(...) : IHandler` |
| `IMediator mediator` endpoint parameter | `CreateShipmentHandler handler` endpoint parameter |
| `AddMediatR(cfg => cfg.RegisterServicesFromAssembly(...))` | `services.AddHandlersFromAssembly(assembly)` |
| `INotification` + `INotificationHandler<T>` + `IPublisher` | `IEvent` + `IEventHandler<T>` + `IEventPublisher` |
| `IPipelineBehavior<,>` | Endpoint filter, explicit call, decorator, or nothing |

Concrete class or `I<UseCase>Handler` interface: follow the repo; without a convention, concrete class.

## Step 1: add the new pieces next to MediatR

```csharp
public interface IHandler;

services.AddScoped<IEventPublisher, EventPublisher>();
services.AddHandlersFromAssembly(typeof(DependencyInjection).Assembly);   // alongside AddMediatR for now
```

Rules:
- One copy of `IHandler`, `IEvent`, `IEventHandler<T>`, `IEventPublisher` in a shared project (or in
  the module, if the repo keeps abstractions per module). `examples/IHandler.cs`, `examples/IEvent.cs`.
- The scan registers a handler as its `IHandler`-derived interface if it has one, otherwise as its
  concrete type, and every closed `IEventHandler<T>`. Scoped. `examples/HandlerRegistrationExtensions.cs`.
- Build. Nothing calls the new code yet, so behavior is unchanged.

## Step 2: migrate one feature at a time

```csharp
private static async Task<IResult> Handle(
    [FromBody] CreateShipmentRequest request,
    IValidator<CreateShipmentRequest> validator,
    CreateShipmentHandler handler,                   // was: IMediator mediator
    CancellationToken cancellationToken)
{
    // validation unchanged
    var response = await handler.HandleAsync(request, cancellationToken);   // was: mediator.Send(request.MapToCommand(), ...)
    return response.IsError ? response.Errors.ToProblem() : Results.Ok(response.Value);
}
```

Rules:
- Move the handler body unchanged. Rename `Handle(TCommand)` to `HandleAsync(...)`, keep every line.
  Refactors (new queries, `AsNoTracking`, splitting into events) go in later commits.
- Delete the command record when it copies the request 1:1, plus its `MapToCommand`. Keep an input record
  when it merges route values, body and user id, or pass them as parameters (`UpdateShipmentStatus`).
- Return types: `Unit` becomes `Task` or `ErrorOr<Success>`; streams become `IAsyncEnumerable<T>`.
- Attach the replacement for every behavior that use case relied on in the same commit (Step 3).
- Build and run that module's tests after each feature. One feature per commit.
- Handler-to-handler `Send`: migrate the callee first, then inject it into the caller. Inside a module only.

## Step 3: replace pipeline behaviors

| Behavior | Replacement |
|---|---|
| Validation | `.AddEndpointFilter<ValidationFilter<TRequest>>()` or an explicit `validator.ValidateAsync` in the endpoint |
| Logging, timing | Usually nothing (request logging, OpenTelemetry); else a line in the handler |
| Transaction | Nothing for one `SaveChangesAsync`; `ExecuteInTransactionAsync` for 2+ saves |
| Exceptions | `IExceptionHandler` + ProblemDetails |
| Authorization | `RequireAuthorization` on the endpoint or group; resource checks in the handler |
| Everything, everywhere | Generic `IHandler<TRequest, TResponse>` + Scrutor `Decorate` |

Details, ordering and the decorator setup: `references/pipeline-behaviors.md`. Authorization changes:
run `/security-review` on the diff.

## Step 4: replace notifications

```csharp
await eventPublisher.PublishAsync(new ShipmentCreatedEvent(shipment), cancellationToken);

internal sealed class DecreaseStockOnShipmentCreated(IStockModuleApi stockApi) : IEventHandler<ShipmentCreatedEvent>
```

Rules:
- One subscriber in the same module: call it directly instead of publishing.
- Keep MediatR's default semantics: sequential, registration order, same scope, first exception stops
  the rest. `examples/EventPublisher.cs` does exactly that.
- Events held as `IEvent` (entity domain event lists) go through the `PublishAsync(IEvent)` overload.
- Semantics table, catch-all handlers, parallel pitfalls: `references/notifications.md`.

## Step 5: cross-module calls and MediatR.Contracts

- Cross-module calls go through the owning module's `PublicApi` interface (`IStockModuleApi`), never by
  injecting another module's handler or making it `public`. A `Send(new GetStockQuery())` across modules
  becomes a method on that interface, implemented in the owning module.
- Contracts in `PublicApi`/`Contracts` projects that implement `IRequest<T>` or `INotification` become
  plain records (or implement your own `IEvent`). Then drop `MediatR.Contracts` from those projects.
- `MediatR.Contracts` 2.0.1 is Apache-2.0. It can stay until last without licensing concerns, but it
  keeps consumers compiling against MediatR types, so remove it before calling the job done.

## Step 6: remove the package and prove it

```bash
dotnet build
dotnet package list --include-transitive | grep -E '^\s*> MediatR'    # must print nothing
grep -rnE 'using MediatR|IRequest<|INotification\b|IMediator|ISender' --include='*.cs' .
```

Rules:
- Order: behaviors, `AddMediatR`, then every `MediatR*` package reference (csproj, `Directory.Packages.props`,
  `Directory.Build.props`), then build. An internal shared library can still bring MediatR in transitively.
- Report both outputs. To keep it out, add an architecture rule (dotnet-module-boundary-tests).

## Gotchas Claude gets wrong

1. **Migrating a handler silently drops its behaviors.** Behaviors only run inside `Send`. The build
   stays green while validation, logging and transactions quietly disappear for that use case.
2. **Endpoint filters don't cover background jobs, consumers or gRPC.** Every non-HTTP caller of `Send`
   needs explicit validation and transactions.
3. **An unregistered handler is read as a request body.** Measured on .NET 10: GET endpoints throw "Body
   was inferred but the method does not allow inferred body parameters"; POST endpoints with `[FromBody]`
   throw "Failure to infer one or more parameters" when endpoints are built. Check the scan covers the type.
4. **A scan that only registers interfaces skips concrete handlers** without an error. Register the
   concrete type when there is no `IHandler`-derived interface.
5. **Base-type notification handlers stop firing.** MediatR called `INotificationHandler<INotification>`
   for every publish (measured); MS DI returns 0 handlers for variant generics (measured).
6. **Publishing through an `IEvent` variable finds nothing** with a generic `GetServices<IEventHandler<TEvent>>`
   (measured). MediatR dispatched by runtime type. Use the runtime-type overload.
7. **`Task.WhenAll` publishers swallow failures** when they catch per handler and then read
   `task.Exception` (measured: the caller saw no exception). They also break on a shared `DbContext`.
8. **Default MediatR publishing is sequential and stops at the first exception** (measured: the second
   handler did not run). A parallel dispatcher changes behavior; don't switch silently.
9. **Lifetimes change.** MediatR registered handlers as Transient by default (measured). Scoped is
   right for `DbContext` users, but a singleton (`BackgroundService`) that injects a scoped handler
   throws "Cannot consume scoped service" with scope validation (measured). Create a scope per run.
10. **Validators registered for the command type stop running** once the command is deleted. Move them
    to the request type; `AddValidatorsFromAssembly(..., includeInternalTypes: true)` for internal ones.
11. **Transactions with retries.** With `EnableRetryOnFailure`, a bare `BeginTransactionAsync` throws;
    wrap it in `CreateExecutionStrategy().ExecuteAsync` and load data inside the lambda.
12. **Scrutor scans pick up the decorator itself** unless open generic types are excluded (measured), and
    `Decorate` throws `DecorationException` when no handler is registered yet (measured).
13. **Behavior order flips with decorators.** MediatR ran the first registered behavior outermost;
    Scrutor's last `Decorate` is outermost.
14. **Removing the direct package is not enough.** `MediatR` and `MediatR.Contracts` also arrive
    transitively; only `--include-transitive` shows it. Grep for `> MediatR`, not for "mediatr" (paths match).
15. **Refactoring while migrating.** Splitting a handler into events, adding `AsNoTracking`, renaming
    routes or changing error bodies in the same commit makes regressions impossible to bisect.
16. **Upgrading to MediatR 13+ "just to be current"** before removing it adds a license key requirement
    and `Microsoft.IdentityModel.JsonWebTokens`. Pin `[12.5.0]` while migrating.

## Files

| File | Covers |
|---|---|
| `references/inventory.md` | Inventory table, every MediatR type mapped to a replacement, migration order, tests |
| `references/pipeline-behaviors.md` | Validation filter, transactions, decorators with Scrutor, non-HTTP callers |
| `references/notifications.md` | MediatR vs dispatcher semantics (measured), parallel pitfalls, cross-module events |
| `references/licensing.md` | Versions, dates, license terms, who pays, staying on 12.5.0, sources |
| `references/templates.md` | Where everything lives in the free modular monolith template, two spots to check |
| `examples/mediatr-inventory.sh` | Read-only grep inventory of MediatR usage |
| `examples/before/*.cs` | The MediatR version: command, query, validation behavior, notification, `AddMediatR` |
| `examples/IHandler.cs`, `HandlerRegistrationExtensions.cs`, `DependencyInjection.cs` | Marker, assembly scan, module registration |
| `examples/*.Endpoint.cs`, `*.Handler.cs` | Three migrated use cases (query, command with filter, command with event) |
| `examples/IEvent.cs`, `EventPublisher.cs`, `ShipmentCreatedEvent.cs` | Event contracts, sequential publisher, two event handlers |
| `examples/ValidationFilter.cs`, `TransactionExtensions.cs` | Behavior replacements |
| `examples/GenericHandlerDecorators.cs` | Optional decorator shape with Scrutor |
