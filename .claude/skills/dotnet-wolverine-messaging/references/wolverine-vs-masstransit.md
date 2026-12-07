# Wolverine vs MassTransit

For a team on MassTransit 8 deciding where to go. Licensing lines checked Nov 2026; check again before
you decide (prices and terms change).

## License and support (checked Nov 12, 2026)

- Wolverine (`WolverineFx`, `WolverineFx.RabbitMQ`): MIT, 6.64.0 released 2026-11-09, targets net9.0 and
  net10.0 (nuget.org).
- MassTransit 8: Apache-2.0, last v8 is 8.5.12 (2026-10-21). The vendor page (massient.com) says support for
  v8 ends December 31, 2026; v8 stays usable under its open-source license.
- MassTransit 9: commercial license (massient.com/license).
- Exit options from v8: buy v9, move to Wolverine (this skill), move to Dapr pub/sub (dotnet-dapr-pubsub),
  or use the broker client directly. Staying on v8 means no fixes from the vendor.

## Side by side

| | Wolverine 6 | MassTransit 8 |
|---|---|---|
| Handler shape | Convention: public `*Handler`/`*Consumer` class, `Handle`/`HandleAsync` method, any parameters | `IConsumer<T>` with `Consume(ConsumeContext<T>)` |
| Dependencies | Constructor or method injection; generated code, so opaque registrations need `AlwaysUseServiceLocationFor<T>()` | Constructor injection from the container |
| Code generation | Runtime (needs `WolverineFx.RuntimeCompilation`) or pre-generated | None |
| In-process mediator | Built in (`InvokeAsync`) | Separate mediator package |
| Retry default | None: first failure dead-letters unless you add a rule | None unless configured; `UseMessageRetry` per bus or endpoint |
| Dead letters on RabbitMQ | Native DLX, `wolverine-dead-letter-queue` or a name per listener | `<queue>_error` per endpoint, `_skipped` for unhandled |
| Topology | Explicit routes or conventional routing | Conventions: exchange per message type, queue per endpoint |
| Durable inbox/outbox | Built in, needs message storage (PostgreSQL, SQL Server, Marten...) | EF Core / MongoDB outbox |
| Sagas | Saga handlers with `Start`/`Handle`, storage-backed | State machines (Automatonymous) |
| Testing | Tracked sessions (`TrackActivity`), `DisableAllExternalWolverineTransports` | `ITestHarness`, consume observers |
| OpenTelemetry | ActivitySource `Wolverine`, meter `Wolverine:<app assembly>` | ActivitySource `MassTransit` |
| Interop | Reads/writes MassTransit and NServiceBus envelopes on RabbitMQ | n/a |

## When Wolverine fits

- You want an MIT library with an active release cadence and are fine with conventions and generated code.
- You also want an in-process mediator or durable messaging with PostgreSQL later.
- You can move one service at a time; interop covers the mixed period.

## When to think twice

- The team relies on MassTransit state machine sagas or its request/response clients across many services.
  Moving those is a rewrite, not a swap.
- Your build or images can't carry Roslyn and you don't want to pre-generate code.
- You need a transport Wolverine doesn't support well. Check the transport list before deciding.

## Mapping MassTransit habits

| MassTransit | Wolverine |
|---|---|
| `AddMassTransit(x => x.AddConsumer<C>())` | `AddWolverine(opts => ...)`; handlers found by convention |
| `IPublishEndpoint.Publish(msg)` | `IMessageBus.PublishAsync(msg)` plus an explicit route |
| `ISendEndpointProvider` / `Send` | `IMessageBus.SendAsync(msg)` (throws if no route) |
| `ReceiveEndpoint("queue", e => ...)` | `ListenToRabbitQueue("queue", q => ...)` |
| `UseMessageRetry(r => r.Exponential(...))` | `opts.Policies.OnException<T>().RetryWithCooldown(...).Then.MoveToErrorQueue()` |
| `context.CancellationToken` | `CancellationToken` parameter |
| Consume observers in tests | Tracked sessions |
