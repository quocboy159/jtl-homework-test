---
name: dotnet-wolverine-messaging
description: >
  Build RabbitMQ messaging in .NET with Wolverine (WolverineFx 6, MIT): AddWolverine, UseRabbitMq,
  ListenToRabbitQueue, convention handlers, discovery across assemblies, PublishAsync vs SendAsync vs
  InvokeAsync, Inline listeners, RetryWithCooldown, dead letter queues, idempotent handlers,
  MassTransit interop (UseMassTransitInterop, DefaultIncomingMessage) to leave MassTransit one service
  at a time, OpenTelemetry, and tracked-session tests with Testcontainers.
  USE FOR: "use Wolverine", "Wolverine RabbitMQ", "replace MassTransit with Wolverine", "Wolverine
  handler not called", "Wolverine retries", "Wolverine dead letter queue", "test Wolverine
  messages", "tracked session", "Wolverine vs MassTransit", "leave MassTransit v8".
  DO NOT USE FOR: the transactional outbox or durable inbox, MassTransit itself (use
  dotnet-masstransit-messaging), Dapr (use dotnet-dapr-pubsub), sync vs async choices (use
  dotnet-choose-communication-style), in-process events (use dotnet-cross-module-communication), or
  Marten event sourcing.
---

# Wolverine Messaging on RabbitMQ

Examples are copied from the microservices template (net10) after moving its Stocks consumer from MassTransit 8
to WolverineFx 6.64.0: it builds on .NET 10 SDK 10.0.401 and all 123 tests pass against containers. "Measured"
facts come from a scratch net10.0 project with MassTransit 8.5.12 on the other side (Nov 2026).

## Check first

1. Read `AGENTS.md` / `CLAUDE.md`. Find the bus in use: `AddMassTransit`, `IConsumer<T>`, raw `RabbitMQ.Client`.
   One bus per flow per service. Moving off MassTransit goes one service at a time, with interop (Step 6).
2. Find which project will call `AddWolverine` and which assembly holds the handlers.
3. List what Wolverine's conventions will pick up: `grep -rnE "public (sealed )?class \w+(Handler|Consumer)\b" src/<Service>*`.
   A public `*Handler` with a `Handle`/`HandleAsync`/`Consume` method becomes a message handler.
4. Find the existing idempotency (processed-messages table, unique index). Keep it. Wolverine adds none without storage.
5. Wolverine is also a mediator. If the repo has its own use-case handlers, use Wolverine only for messaging.
6. If the repo matches the microservices template, follow `references/templates.md`.

## Packages

| Package | Why |
|---|---|
| `WolverineFx.RabbitMQ` | The transport; brings `WolverineFx` |
| `WolverineFx.RuntimeCompilation` | Required since 6.0 for the default `TypeLoadMode.Dynamic`. Without it the host fails at startup ("no IAssemblyGenerator") |
| Not `WolverineFx.EntityFrameworkCore` / `.Postgresql` | Message storage (durable inbox/outbox, scheduled messages): out of scope here |

Pin `[6.64.0,7.0.0)` in `Directory.Packages.props`. MIT, net9.0 and net10.0 only since 6.0 (5.x keeps
net8.0), weekly releases (checked Nov 2026).

## Step 1: register Wolverine and one listener per event

```csharp
services.AddWolverine(opts =>
{
    opts.Discovery.IncludeAssembly(typeof(ShipmentCreatedHandler).Assembly);
    opts.Discovery.CustomizeHandlerDiscovery(q => q.Excludes.Implements<IHandler>()); // use-case handlers
    opts.CodeGeneration.AlwaysUseServiceLocationFor<IDecreaseStockHandler>();

    opts.UseRabbitMq(new Uri(rabbitMqConnectionString)).AutoProvision();

    opts.ListenToRabbitQueue("stock-service.shipment-created",
            q => q.BindExchange("ShipmentService.PublicApi:ShipmentCreatedEvent"))
        .DefaultIncomingMessage<ShipmentCreatedEvent>()
        .UseMassTransitInterop()      // only when the publisher is MassTransit
        .ProcessInline()
        .DeadLetterQueueing(new DeadLetterQueue("stock-service.shipment-created.errors"));
});
```

Rules:
- Call `AddWolverine` (or `builder.UseWolverine`) once per host. It scans only the application assembly (inferred
  from the caller): name the handler assembly with `IncludeAssembly`. Exclude the repo's own handlers (marker
  interface or `[WolverineIgnore]`); `opts.DescribeHandlerMatch(typeof(X))` explains every hit and miss.
- Each service listens on its own queue, `<service>.<event>`, bound to the publisher's exchange. Two
  services on one queue compete: each message reaches only one of them.
- `AutoProvision()` declares the queue, the binding and a durable fanout exchange (MassTransit's shape).
- `ProcessInline()` acks after the handler succeeds: the RabbitMQ default (measured: 1 listener, 1 message at
  a time), written so the choice is visible. `BufferedInMemory()` acks on receipt and loses in-flight messages
  on a crash. Durable mode needs message storage (out of scope).
- Name the dead letter queue per listener. The default, `wolverine-dead-letter-queue`, is shared by every listener.

## Step 2: a thin handler

```csharp
public sealed class ShipmentCreatedHandler(IDecreaseStockHandler decreaseStockHandler, ILogger<ShipmentCreatedHandler> logger)
{
    public async Task HandleAsync(ShipmentCreatedEvent message, CancellationToken cancellationToken)
    {
        var products = message.Products.Select(x => new ProductStock(x.Product, x.Quantity)).ToList();
        var result = await decreaseStockHandler.HandleAsync(new DecreaseStockRequest(message.OrderId, products), cancellationToken);
        if (result.IsError)
            logger.LogWarning("Could not decrease stock for order '{OrderId}': {@Errors}", message.OrderId, result.Errors);
    }
}
```

Rules:
- Public class, name ends in `Handler` or `Consumer`, method `Handle`/`HandleAsync`/`Consume`/`ConsumeAsync`,
  message first, no interface. Constructor and method parameters are injected. Map, call the use case, nothing else.
- A business failure (insufficient stock, unknown product) is logged and the message is acknowledged.
  Throw only for what a retry can fix. Return `Task`: a returned object is published as a cascading message.
- 6.x forbids service location in generated code by default. `AddDbContext` with an options lambda, factory
  registrations and internal types need it: allow it per type with `AlwaysUseServiceLocationFor<T>()`.

## Step 3: publish, send, invoke

| Call | Use for | Notes |
|---|---|---|
| `bus.PublishAsync(msg)` | Events, 0..n subscribers | No route: dropped with one Information log (measured) |
| `bus.SendAsync(msg)` | Commands that must have a receiver | No route: throws `IndeterminateRoutesException` (measured) |
| `bus.InvokeAsync(msg)` | In-process call, waits for the handler | Only retry rules apply on failure |

Route outgoing messages explicitly: `opts.PublishMessage<T>().ToRabbitExchange("...")`. `IMessageBus` is
scoped: resolve it from a scope in tests and background services.

## Step 4: retries and dead letters

```csharp
opts.Policies.OnException<NpgsqlException>(ex => ex.IsTransient)
    .OrInner<NpgsqlException>(ex => ex.IsTransient)
    .Or<TimeoutException>()
    .RetryWithCooldown(100.Milliseconds(), 1.Seconds(), 5.Seconds())
    .Then.MoveToErrorQueue();
```

Rules:
- Retry only transient exceptions. No matching rule = dead-lettered after the first failure; three
  cooldowns = 4 attempts, then the dead letter queue; an unreadable message goes there at once (measured).
- `RetryWithCooldown` waits on the listener, so the queue stalls: keep the total to seconds.
- No `ScheduleRetry` without message storage: the delivery stayed unacked after the retry succeeded (measured).
- Requeue, Discard, per-handler rules, replaying dead letters: `references/error-handling.md`.

## Step 5: duplicates change nothing

```csharp
catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
{
    return Result.Success;   // a concurrent delivery of the same order already decreased stock
}
```

RabbitMQ delivers at least once (crash before the ack, publisher retry, cut-over overlap). Write a
business-key marker (OrderId) in the same `SaveChanges` as the change, behind a unique index; check it first
and treat the unique violation as "already done". Wolverine's durable inbox needs message storage: out of scope.

## Step 6: leave MassTransit one service at a time

1. Keep the contract in the publisher's PublicApi project. MassTransit publishes it to the fanout exchange
   `<Namespace>:<TypeName>`, e.g. `ShipmentService.PublicApi:ShipmentCreatedEvent`.
2. Listen on a new queue bound to that exchange, with `.DefaultIncomingMessage<T>().UseMassTransitInterop()`.
3. The MassTransit side keeps its default envelope serializer (not raw JSON). In the migrated service, remove
   `AddMassTransit`, the `IConsumer<T>` class and the MassTransit packages.
4. After deploying, move what is left in the old MassTransit queue into the new one (shovel; duplicates are
   harmless after Step 5), then delete the old queue and its `_error` / `_skipped` queues.
5. Publishing back to MassTransit: `examples/PublishToMassTransit.cs`. Details: `references/masstransit-interop.md`.

## Step 7: traces and metrics

Add `.AddSource("Wolverine")` and `.AddMeter("Wolverine*")`. The receive span joins the MassTransit
publisher's trace; the meter is `Wolverine:<application assembly>` (both measured).

## Step 8: tests that wait for the real work

```csharp
var host = factory.Services.GetRequiredService<IHost>();
var session = await host.TrackActivity()
    .IncludeExternalTransports()
    .Timeout(TimeSpan.FromSeconds(30))
    .WaitForMessageToBeReceivedAt<ShipmentCreatedEvent>(host)
    .ExecuteAndWaitAsync((IMessageContext _) => massTransitBus.Publish(@event));

session.Executed.SingleMessage<ShipmentCreatedEvent>().OrderId.ShouldBe("ORD-1");
```

Publish the way the real publisher does (a MassTransit bus in the test project) to a RabbitMQ container;
calling the handler directly proves nothing about the wiring. Cover: the event reaches the handler, the same
event twice changes stock once, a business failure is acknowledged without retry, an unreadable message lands
in the named error queue. No `Task.Delay`. More: `references/testing.md`.

## Gotchas Claude gets wrong

1. **No `WolverineFx.RuntimeCompilation`.** Since 6.0 the host won't start in the default Dynamic mode.
2. **Interop listener without `DefaultIncomingMessage<T>()`.** Wolverine can't read the type from MassTransit
   headers on RabbitMQ: every message is dead-lettered with "The envelope has no Message or MessageType name".
3. **Reuses MassTransit's queue names.** The declare fails with `PRECONDITION_FAILED` (`x-dead-letter-exchange`),
   the host still starts, the listener has 0 consumers. Same for an existing `<queue>_error`. Fresh test
   containers hide both (measured). Use new names.
4. **Ignores the service location error.** Startup is fine; the first message fails code generation and is
   dead-lettered, later ones fail with "Frame chain is being re-arranged". Add `AlwaysUseServiceLocationFor<T>()`.
5. **Handlers in another assembly** are not scanned unless `IncludeAssembly` names it.
6. **Use-case handlers become message handlers.** `DecreaseStockHandler.HandleAsync(DecreaseStockRequest, ct)` matches.
7. **`PublishAsync` with no route** drops the message without an error; tests that `InvokeAsync` still pass.
8. **Expects MassTransit's retry.** Without a rule the first failure dead-letters. Retrying business failures
   only fills the dead letter queue.
9. **`ScheduleRetry`, `BufferedInMemory` or `UseDurableInbox` "for safety"**: unacked deliveries, lost
   messages on a crash, message storage nobody asked for.
10. **Leaves the old MassTransit queue bound.** It keeps a copy of every event forever.
11. **Tracked session that doesn't wait.** For a message published by another bus, only
    `WaitForMessageToBeReceivedAt<T>(host)` makes the session wait. With `IncludeExternalTransports()` alone it
    returned at once, nothing executed, no error (measured). The default timeout is 5 s and the first
    message compiles the handler; set 30 s. Any handler exception fails the session.
12. **Several `WebApplicationFactory` hosts with `Environment.SetEnvironmentVariable` connection strings.**
    Parallel fixtures overwrite each other (measured). Use `builder.UseSetting(...)` or one shared fixture.
13. **Adds `RunJasperFxCommands(args)`** (tests then need `JasperFxEnvironment.AutoStartHost = true`) or **`AddMeter("Wolverine")`** (matches nothing; use `"Wolverine*"`).

## Files

| File | Covers |
|---|---|
| `references/routing-and-listeners.md` | Setup, explicit vs conventional routing, listener modes, parallelism, declared queues, `ExternallyOwned` |
| `references/error-handling.md` | Rules, measured defaults, per-handler policies, dead letter modes, replaying dead letters |
| `references/masstransit-interop.md` | Exchange names, inbound and outbound interop, cut-over and old queue cleanup |
| `references/testing.md` | Tracked sessions, MassTransit publisher in tests, error-path tests, several hosts, codegen |
| `references/wolverine-vs-masstransit.md` | Comparison table, license notes, when each fits |
| `references/templates.md` | The microservices template: files to change for Stocks, what stays on MassTransit |
| `examples/DependencyInjection.cs` | Stocks registration: discovery, service location, listener with interop, error rules |
| `examples/ShipmentCreatedHandler.cs` | Thin Wolverine handler calling the existing use case |
| `examples/DecreaseStock.Handler.cs` | Idempotent use case: OrderId marker, unique index, unique violation as success |
| `examples/StockWebApplicationFactory.cs`, `examples/DecreaseStockTests.cs` | Test host with a MassTransit publisher bus and a tracked-session helper; tests for delivery, duplicate, business failure, error queue |
| `examples/PublishToMassTransit.cs` | Wolverine publishing to MassTransit consumers |
