# Replacing INotification and Publish

## First ask: does it need an event at all?

- One notification, one handler, same module: call the code directly (a private method or a small
  service). An event with one subscriber is indirection you pay for in debugging.
- One notification, several reactions, or reactions in other modules: an in-process event dispatcher.
- The reaction must survive a crash or run in another process: this is messaging, not a dispatcher.
  Use an outbox with dotnet-masstransit-messaging, dotnet-wolverine-messaging or dotnet-dapr-pubsub.

## MediatR semantics you must keep (measured on MediatR 12.5.0)

| Behavior | MediatR default (`ForeachAwaitPublisher`) | `examples/EventPublisher.cs` |
|---|---|---|
| Order | Sequential, registration order | Sequential, registration order |
| First handler throws | Exception propagates, later handlers do **not** run | Same |
| Scope | Caller's scope (same `DbContext` instance) | Same |
| `Publish(object)` / variable typed `INotification` | Dispatches by runtime type | `PublishAsync(IEvent)` overload dispatches by runtime type |
| Handler for a base type (`INotificationHandler<INotification>`) | Called for every notification | **Not called**: MS DI does not resolve variant generics |
| No handlers | No-op | No-op |

Measured with a probe: a catch-all `INotificationHandler<INotification>` ran for every publish under
MediatR; `GetServices<IEventHandler<ShipmentCreated>>()` returned 0 handlers when only
`IEventHandler<IEvent>` was registered. Find catch-all handlers in the inventory (audit logs, outbox
writers) and register them explicitly for each event type, or call them from the publisher.

## The dispatcher

```csharp
public async Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken) where TEvent : IEvent
{
    foreach (var handler in serviceProvider.GetServices<IEventHandler<TEvent>>())
    {
        await handler.HandleAsync(@event, cancellationToken);
    }
}
```

- Inject `IServiceProvider` into a **scoped** publisher so handlers share the request scope.
- Register event handlers as `IEventHandler<T>` for every closed interface a class implements
  (`examples/HandlerRegistrationExtensions.cs`).
- Domain events collected as `List<IEvent>` on entities: call the `PublishAsync(IEvent)` overload.
  The generic overload with `TEvent = IEvent` finds no handlers (measured) and silently does nothing.

## Parallel publishing: only on purpose

`Task.WhenAll` over handlers looks faster, but:
- handlers in one scope share one `DbContext`, which does not support parallel operations ("A second
  operation was started on this context instance", EF Core docs);
- it changes the failure behavior callers relied on.

If you do run handlers in parallel, give each handler its own scope (`IServiceScopeFactory`) and
collect failures from the **results** of the tasks:

```csharp
var outcomes = await Task.WhenAll(handlers.Select(h => RunAndCatchAsync(h, @event, ct)));
var failures = outcomes.OfType<Exception>().ToList();   // RunAndCatchAsync returns the exception or null
```

A common bug: catch inside `RunAndCatchAsync`, then check `task.Exception`. The tasks never fault, so
`task.Exception` is always null and every handler failure is swallowed (measured: no exception reached
the caller while one handler threw).

## Moving the reactions without changing behavior

The first migration keeps the same reactions in the same order. If the old handler called the Carriers
module then the Stocks module inline, and you now want two event handlers, that is a second change:
order, partial failure and retries all change. Do it in its own commit, after MediatR is gone.

## Events across modules

- The event record lives where the consumers can see it. In-module events stay `internal` in the
  `Features` project. Events another module reacts to go in the publishing module's `PublicApi` (or a
  `Contracts`/`IntegrationEvents` project), as plain records implementing your own `IEvent` from a shared
  abstractions project, never `MediatR.INotification`.
- The handler lives in the consuming module and only uses the event record. It must not reference the
  publisher's `Features` or `Domain` projects.
- An in-process event runs inside the publisher's request. If the process stops after the publisher's
  `SaveChangesAsync` and before a handler finishes, that reaction is lost; MediatR had the same limit.
  For "must happen eventually" reactions use an outbox; that is a messaging decision, not part of
  removing MediatR.
