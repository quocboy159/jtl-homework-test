# Inventory: find every MediatR touch point before changing code

Run `examples/mediatr-inventory.sh <repo-root>` (read-only, plain `grep`, works without ripgrep), then
confirm the package graph:

```bash
dotnet package list --include-transitive          # .NET 10 SDK syntax
dotnet list package --include-transitive          # older syntax, still works on .NET 10
dotnet package list --include-transitive --format json   # for scripts
```

Grep the output for lines that start with `> MediatR`, not for the word `mediatr`: the project path
itself may contain it.

## What to write down

Make one table per module and keep it in the PR description or a scratch file. One row per use case:

| Request type | Handler | Called from | Behaviors it relies on | Notifications it publishes |
|---|---|---|---|---|
| `CreateShipmentCommand` | `CreateShipmentCommandHandler` | `POST /api/shipments` | Logging, Validation | `ShipmentCreatedNotification` |
| `UpdateShipmentStatusCommand` | `UpdateShipmentStatusHandler` | `POST /api/shipments/{n}/update-status` | Logging, Validation (validator on the command) | none |
| `GetShipmentByNumberQuery` | `GetShipmentByNumberQueryHandler` | `GET /api/shipments/{n}` | Logging | none |

"Called from" matters most. Look for `Send`/`Publish` in:
- endpoints and controllers (the easy part);
- other handlers (`mediator.Send` inside a handler: handler-to-handler calls);
- `BackgroundService`, Quartz/Hangfire jobs, message consumers, gRPC services, GraphQL resolvers,
  SignalR hubs, `IHostedService` startup code;
- EF Core `SaveChanges` interceptors or a `DbContext` override that publishes domain events;
- tests that mock `IMediator`/`ISender` or assert `Send` was called.

Behaviors apply to every `Send`, whatever the caller. Endpoint filters only apply to HTTP. Every
non-HTTP caller in the table needs its own answer for validation, logging and transactions.

## Map every MediatR type to its replacement

| MediatR | Replacement |
|---|---|
| `IRequest<T>` command/query record | Delete it when it copies the HTTP request 1:1; pass the request record (or plain parameters) to the handler. Keep a separate input record when it combines route values, body and user id |
| `IRequestHandler<TReq, TRes>` | `sealed class XHandler : IHandler` with `Task<TRes> HandleAsync(..., CancellationToken)` |
| `IRequest` / `Unit` | `Task` (or `ErrorOr<Success>` / your Result type) |
| `IMediator`, `ISender` in endpoints | Inject the handler class (or its interface) as an endpoint parameter |
| `IPublisher.Publish` | `IEventPublisher.PublishAsync`, or a direct call when there is exactly one reaction |
| `INotification` / `INotificationHandler<T>` | `IEvent` / `IEventHandler<T>` (`references/notifications.md`) |
| `IPipelineBehavior<,>` | Endpoint filter, explicit call, decorator, or nothing (`references/pipeline-behaviors.md`) |
| `IRequestPreProcessor<T>` / `IRequestPostProcessor<T,R>` | Code at the start/end of the handler, or an endpoint filter |
| `IRequestExceptionHandler` / `IRequestExceptionAction` | `IExceptionHandler` (global) or try/catch in the one handler that needs it |
| `IStreamRequest<T>` / `IStreamRequestHandler` / `CreateStream` | Handler method returning `IAsyncEnumerable<T>`; Minimal APIs stream it as JSON |
| `INotificationPublisher` (`TaskWhenAllPublisher`) | Decide per event; the default dispatcher stays sequential |
| `AddMediatR(cfg => ...)` | `AddHandlersFromAssembly(...)` plus `AddScoped<IEventPublisher, EventPublisher>()` |
| `MediatR.Extensions.Microsoft.DependencyInjection` (pre-12 apps) | Same as `AddMediatR`; remove the package with MediatR |

## Order of work

1. Leaf queries first (no behaviors beyond logging, no notifications, nobody else calls them).
2. Commands that rely on behaviors: attach the replacement in the same commit.
3. Handlers called by other handlers: migrate the callee first, then inject it into the caller.
4. Notifications and their handlers.
5. Behaviors, `AddMediatR`, then the packages.

One feature per commit, build after each. Run the test suite at least per module.

## Tests

- Tests that mock `IMediator` to unit test an endpoint usually go away: test the handler directly
  with its real dependencies, or test the endpoint through `WebApplicationFactory`.
- Tests that call `mediator.Send(new XCommand(...))` against a real container become
  `scope.ServiceProvider.GetRequiredService<XHandler>().HandleAsync(...)`.
- Writing new tests is out of scope: use dotnet-write-unit-tests or dotnet-write-integration-tests.
