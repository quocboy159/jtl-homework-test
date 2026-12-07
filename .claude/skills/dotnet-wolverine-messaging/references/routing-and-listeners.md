# Routing and listeners

WolverineFx 6.64.0 on RabbitMQ. "Measured" means checked against a RabbitMQ 3 container in Nov 2026.

## Registration

```csharp
// IServiceCollection form: fits a Features project that owns its own registration
services.AddWolverine(opts => { ... });

// Host builder form, in Program.cs
builder.UseWolverine(opts => { ... });
```

- One call per host. The application assembly (scanned for handlers) is inferred from the code that calls
  it. Measured: called from `StockService.Features`, the application assembly was `StockService.Features`,
  not the host. Set `opts.ApplicationAssembly` only when the inference is wrong; prefer
  `opts.Discovery.IncludeAssembly(typeof(SomeHandler).Assembly)` to name extra assemblies.
- `[assembly: WolverineModule]` on a library also makes Wolverine scan it.
- Connection: `opts.UseRabbitMq(new Uri("amqp://user:pass@host:5672"))`, a connection string overload, or
  `opts.UseRabbitMq(factory => { factory.HostName = ...; })`. Aspire: `UseRabbitMqUsingNamedConnection("rabbitmq")`
  reads `ConnectionStrings:rabbitmq`; keep `.WaitFor(rabbitMq)` in the AppHost so `AutoProvision` finds the broker.

## Discovery rules (docs, confirmed with DescribeHandlerMatch)

- Candidate types: public, concrete classes whose names end in `Handler` or `Consumer`, or that implement
  `IWolverineHandler`, or carry `[WolverineHandler]`. Static classes need the attribute.
- Candidate methods: public `Handle`, `Handles`, `Consume`, `Consumes`, each with an optional `Async` suffix
  (plus saga names `Start`, `Orchestrate`, `NotFound`...). The first parameter is the message.
- Discovery is additive. Exclude with `[WolverineIgnore]` (type or method) or
  `opts.Discovery.CustomizeHandlerDiscovery(q => q.Excludes.Implements<IHandler>())`. Other filters:
  `Excludes.InNamespace(...)`, `Excludes.WithNameSuffix(...)`, `Excludes.WithAttribute<T>()`.
- `opts.Discovery.DisableConventionalDiscovery()` plus `IncludeType<T>()` gives a fully explicit list.
- Debug: `Console.WriteLine(opts.DescribeHandlerMatch(typeof(MyHandler)))`. It prints whether the assembly
  is scanned, which filter excluded the type, and HIT/MISS for every method rule.

## Explicit routing (preferred)

```csharp
opts.UseRabbitMq(new Uri(cs)).AutoProvision();

// Incoming: our queue, bound to the publisher's fanout exchange
opts.ListenToRabbitQueue("stock-service.shipment-created", q => q.BindExchange("ShipmentService.PublicApi:ShipmentCreatedEvent"));

// Outgoing: one exchange per event type, consumers bind their own queues to it
opts.PublishMessage<StockDecreasedEvent>().ToRabbitExchange("stock-decreased");

// Outgoing command straight to one queue
opts.PublishMessage<ReserveStock>().ToRabbitQueue("stock-service.reserve-stock");
```

- `AutoProvision()` declares exchanges, queues and bindings at startup. Measured: an exchange created by
  `BindExchange(name)` is a durable fanout, the same shape MassTransit declares, so either side can create it first.
- Without `AutoProvision()` the objects must exist. `.ExternallyOwned()` on a listener or subscriber stops
  Wolverine from declaring that object at all (useful when ops owns the topology).
- `UseConventionalRouting()` derives queue and exchange names from message types. It saves lines in a
  Wolverine-only system; in a mixed system the explicit form above is easier to reason about. If you use it,
  list the declared queues in the management UI and check that every service has its own.

## What Wolverine declares (measured)

| Object | Arguments |
|---|---|
| Your queue | durable, `x-dead-letter-exchange` = its dead letter exchange |
| `wolverine-dead-letter-queue` (exchange + queue) | default dead letter target for every listener |
| `<name>.errors` (when you call `DeadLetterQueueing`) | durable fanout exchange + queue |
| `wolverine.response.<guid>` | per node reply queue, `x-expires` 30 min |

Declaring a queue that already exists with other arguments fails with `PRECONDITION_FAILED - inequivalent
arg`. Measured: the host still starts, logs the error repeatedly, and the listener never gets a consumer.
Fix by using a new queue name, deleting the old queue, or `ExternallyOwned()` with matching settings.

## Listener modes

| Mode | Call | Ack | Crash while processing | Needs storage |
|---|---|---|---|---|
| Inline | `.ProcessInline()` (RabbitMQ default, measured) | After the handler succeeds | Redelivered | No |
| Native ack, parallel | `.ProcessInParallelWithNativeAcks()` (6.30+, docs) | After the handler succeeds | Redelivered | No |
| Buffered | `.BufferedInMemory()` | On receipt (docs) | Lost | No |
| Durable | `.UseDurableInbox()` | Around the inbox insert (docs) | Recovered from the database | Yes (out of scope) |

- Measured defaults for a RabbitMQ listener: Inline, `ListenerCount` 1, one message at a time. A slow
  handler or a long `RetryWithCooldown` holds the whole queue.
- More throughput without losing messages: `.ListenerCount(4)` (several inline consumers, ordering is
  lost) or native-ack parallel mode. Both keep "ack after success". Measure before changing.
- Local queues: every message type with a handler also gets an in-memory local queue
  (`local://<type>/`, Buffered). `PublishAsync` of that type inside the same process goes there, not to RabbitMQ,
  unless you route it explicitly.

## Publish, send, invoke (measured)

- `PublishAsync` with no route: no exception, one Information log "No routes can be determined", message dropped.
- `SendAsync` with no route: `IndeterminateRoutesException`.
- `InvokeAsync`: runs the handler inline in the caller's process and returns. Only retry rules apply on
  failure; other actions need the handler to return a result instead.
- Returning a value from a handler publishes it as a cascading message, with the same routing rules.
