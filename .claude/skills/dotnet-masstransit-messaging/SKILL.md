---
name: dotnet-masstransit-messaging
description: >
  Build MassTransit v8 messaging on RabbitMQ and Azure Service Bus: contracts in the
  publisher's PublicApi, Publish vs Send, thin IConsumer<T>, endpoint names that don't collide across
  services, idempotent consumers with a unique index, short UseMessageRetry with Ignore<T>, business
  failures as events, _error and _skipped queues, AddMassTransitTestHarness and Testcontainers,
  OpenTelemetry, and pinning [8.5.12,9.0.0) because v9 is commercial.
  USE FOR: "add a MassTransit consumer", "publish an event to RabbitMQ", "consumer runs twice",
  "idempotent consumer", "message retry", "messages in the _error queue", "test a consumer",
  "AddMassTransitTestHarness", "is MassTransit paid now", "MassTransit v8 end of support".
  DO NOT USE FOR: the transactional outbox (out of scope), Wolverine (use dotnet-wolverine-messaging),
  Dapr pub/sub (use dotnet-dapr-pubsub), sync vs async choices (use dotnet-choose-communication-style),
  in-process events (use dotnet-cross-module-communication), HTTP retries (use dotnet-add-resilience).
---

# MassTransit v8 Messaging

Examples compile on .NET 10 (SDK 10.0.401) with MassTransit.RabbitMQ 8.5.12, EF Core 10 and Npgsql;
the 5 tests in `examples/ConsumerTests.cs` pass against RabbitMQ 3.13 and PostgreSQL 17 containers.
Queue names, harness timing and the v9 license error below were measured, not copied from docs.

## Check first

1. Read `AGENTS.md` / `CLAUDE.md`. Find one publish (`IPublishEndpoint.Publish` after `SaveChanges`)
   and one consumer (`IConsumer<T>`, usually in `Events/`) and copy their layout, naming and logging.
2. Find the registration (`AddMassTransit`): endpoint name formatter, `.Endpoint(...)`, retry, transport.
   New consumers follow the same pattern.
3. Find the version: `MassTransit` in `Directory.Packages.props` or the csproj. An exact 8.x pin can
   stay inside a feature change; suggest the range below in your summary. Never move to 9.x.
4. Simpler tool: events inside one deployable (modular monolith) go to
   `dotnet-cross-module-communication`; a call that needs an answer now is HTTP, not a message.
5. If the repo matches the microservices template, read `references/templates.md`.

## License and version pin

Checked Nov 12, 2026 (https://massient.com, https://massient.com/license, nuget.org): MassTransit v8
is free and open source (Apache-2.0) but unsupported from Jan 1, 2027; v9 (since Jan 6, 2026) is
commercial. Tell the user this in one line when you add or touch MassTransit, with the exits:
buy v9 (100% discount for organizations under US$1M revenue, without support), move to Wolverine
(`dotnet-wolverine-messaging`), Dapr pub/sub (`dotnet-dapr-pubsub`), or a raw broker client. Don't
choose for them and don't set up v9.

```xml
<PackageVersion Include="MassTransit" Version="[8.5.12,9.0.0)" />
<PackageVersion Include="MassTransit.RabbitMQ" Version="[8.5.12,9.0.0)" />
```

Rules:
- Use the range when you add MassTransit or are asked to update it, on every MassTransit package
  (`MassTransit.Azure.ServiceBus.Core` too). 8.5.6 is the first
  8.x with net10.0 assets; 8.5.12 (Oct 21, 2026) is the latest v8 build.
- No `*` or open ranges. Add a Dependabot/Renovate ignore rule for `>= 9.0.0` (`references/license.md`).
- v9 without a license fails at host start with `ConfigurationException` ("License must be specified
  ... MT_LICENSE"), so an accidental bump takes every service down.

## Contracts

```csharp
namespace StockService.PublicApi;
public sealed record StockReservationFailedEvent(string OrderId, IReadOnlyList<StockReservationFailure> Failures, DateTime FailedAt);
public sealed record StockReservationFailure(string Product, string ErrorCode);
```

Rules:
- The publisher's PublicApi (contracts) project owns the record; consumers add a project reference.
  The RabbitMQ exchange is `StockService.PublicApi:StockReservationFailedEvent`: namespace + type name
  is the identity, so a copied record never receives anything.
- Events past tense, commands imperative. Ids, codes and needed data only: no emails or addresses.
- Reuse the API's error codes (`Stocks.InsufficientStocks`). Evolve by adding optional properties.

## Publish, send and consumers

```csharp
public async Task Consume(ConsumeContext<ShipmentCreatedEvent> context)
{
    var result = await handler.HandleAsync(context.Message.OrderId, products, context.CancellationToken);
    if (result.Outcome == ReservationOutcome.Rejected)
    {
        await context.Publish(new StockReservationFailedEvent(context.Message.OrderId, failures, DateTime.UtcNow),
            context.CancellationToken);
    }
}
```

Rules:
- Publish events (every subscribed service gets a copy); send commands to one named queue with
  `GetSendEndpoint(new Uri("queue:reserve-stock"))`. No `EndpointConvention.Map`.
- Consumers stay thin: map the message, call the use-case handler, pass `context.CancellationToken`,
  publish with `context.Publish` so the conversation and trace carry over.
- From an HTTP handler: write, `SaveChanges`, then publish. The crash window between the two loses the
  event; closing it needs the transactional outbox, which is out of scope here.
- One queue per service per consumer: `.Endpoint(e => e.InstanceId = "stock-service")` gives
  `shipment-created-stock-service`; a prefixed `KebabCaseEndpointNameFormatter("stocks", false)` gives
  `stocks-shipment-created`. Set `ConcurrentMessageLimit` per endpoint when the handler is heavy.

## Idempotency

Delivery is at least once, and with default concurrency two copies of one message run at the same time.

- Dedupe by business key (`OrderId`), never by `MessageId`. A marker row with a unique index, written
  in the same transaction as the effect, is the guarantee; the "already processed?" read is a shortcut.
- On a duplicate-key error, rethrow (the retry reads the winner's marker) or treat it as done.
- Store the outcome. A duplicate of a rejected order publishes the failure again (the receiver is
  idempotent); a duplicate of a success publishes nothing.
- Shared counters: a guarded `ExecuteUpdateAsync` (`Where(x => x.AvailableQuantity >= qty)`) or a
  concurrency token. Never load, subtract, save. `examples/IdempotentDecrease.cs` has both.
- State changes that are naturally idempotent (cancel an already cancelled shipment) only need a status
  check through the domain method.

## Failures

```csharp
bus.AddConfigureEndpointsCallback((_, _, endpoint) => endpoint.UseMessageRetry(r =>
{
    r.Intervals(TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
    r.Ignore<ValidationException>();
    r.Ignore<ArgumentException>();
}));
```

| Failure | Consumer does |
|---|---|
| Transient (database down, timeout, unique race) | Throw: short retry, then `<queue>_error` |
| Business (unknown product, not enough stock) | Don't throw: publish a failure event |
| Nothing to do (unknown order, already cancelled, can't cancel a delivered shipment) | Log and return (ack) |

Rules:
- Retry holds the message and a concurrency slot while it waits: seconds, not minutes.
- `UseDelayedRedelivery` on RabbitMQ needs the delayed-message plugin (not in `rabbitmq:3-management`).
  Without it, rely on retry plus `_error` and a re-drive. Details: `references/idempotency-and-failures.md`.
- `_error` (faulted, with `MT-Fault-*` headers) and `_skipped` (no consumer for the type) need an owner,
  an alert and a re-drive plan.

## Tests

- Business logic: call the handler with a real database. Wiring: publish through a real RabbitMQ
  (Testcontainers) and poll the database or the harness with a timeout. Filter every check by this
  test's `OrderId`.
- Cover: failure published, receiver changed state, same message twice changes nothing and faults
  nothing, unknown order acked, duplicate after success publishes nothing.
- With the harness, keep `UsingRabbitMq` in `AddMassTransitTestHarness`; check faults with
  `Published.Select<Fault<T>>(filter)`. Recipes: `references/testing.md`.
- "Nothing was published" needs no sleep: record publishes in process (the harness, or
  `bus.ConnectPublishObserver` with `PostPublish`), wait until the input is consumed, then assert.
  A consumer's publish is recorded before its consume completes; a test queue bound to the exchange
  receives later, which is what tempts a `Task.Delay`.

## Observability

- Tracing: `.AddSource(DiagnosticHeaders.DefaultListenerName)` ("MassTransit").
- Metrics: `.AddMeter(InstrumentationOptions.MeterName)` ("MassTransit"), for
  `messaging.masstransit.consume.errors`, `.retries`, `.duration` and friends. Traces alone don't
  show retry storms.
- Log ids (`{OrderId}`, `{ShipmentNumber}`) and error codes, never `{@Message}` or `{@Errors}`.

Azure Service Bus: same consumers and rules with `UsingAzureServiceBus`; see
`references/contracts-and-routing.md` for topics, tiers, dead-lettering and name limits.

## Gotchas Claude gets wrong

1. **Shared queue.** Two services with a `ShipmentCreatedConsumer` and the kebab formatter both read
   `shipment-created`: each event reaches only one of them. Use `InstanceId` or a prefix.
2. **Copies the contract** into the consumer service under another namespace: different exchange,
   nothing arrives, no error.
3. **Publishes before `SaveChanges`** without a bus outbox: events for rows that never commit.
4. **Long retry on everything.** `Exponential(10, 5s, 60s, 5s)` blocks slots for minutes and retries
   validation errors 10 times.
5. **Throws for business failures** (fills `_error` after retries) or **only logs them** (the waiting
   service never finds out). Publish a failure event.
6. **Check-then-insert without a unique index.** Concurrent duplicates both pass the check.
7. **Read-modify-write of a quantity** in concurrent consumers loses updates.
8. **Trusts `Consumed.Any<T>()`.** It is true when the consumer threw, and without a filter it matches
   other tests' messages. Check `Fault<T>` with a filter.
9. **Trusts `harness.Any` in a shared fixture.** After 1.2 s idle it returns `false` at once. Poll.
10. **`AddMassTransitTestHarness()` without a transport** silently swaps RabbitMQ for in-memory: queue
    names, bindings and serialization go untested.
11. **Removes or renames a consumer** and leaves the queue: messages pile up unread or in `_skipped`.
12. **Floating versions or a bot bump to v9.** The bus fails to start without a license key.
13. **No MassTransit meter.** Add `AddMeter`, not just the trace source.
14. **Logs whole messages** (`{@Event}`) and copies the receiver's email into new events.
15. **Adds an outbox, a saga or a v9 upgrade** nobody asked for. Out of scope: mention, don't build.
16. **`Task.Delay` before a negative assertion.** Slow and still flaky. Wait for the consume, then
    check an in-process publish record.

## Files

| File | Covers |
|---|---|
| `references/contracts-and-routing.md` | Contracts, publish vs send, endpoint names (measured), concurrency, Azure Service Bus |
| `references/idempotency-and-failures.md` | Markers, guarded updates, retry, redelivery, `_error`/`_skipped`, fault headers |
| `references/testing.md` | Harness on RabbitMQ, measured harness behavior, polling, negative assertions, WebApplicationFactory |
| `references/license.md` | Dated v8/v9 facts, the v9 startup error, update-bot rules, exit options |
| `references/templates.md` | Microservices template: paths, registration, recipe, known issues, test fixtures |
| `examples/StockReservationFailedEvent.cs` | Contract in the publisher's PublicApi |
| `examples/IdempotentDecrease.cs` | Stocks consumer + handler: outcome marker, guarded update, failure event |
| `examples/StockReservationFailedConsumer.cs` | Shipments consumer: ack unknown and cancelled, domain `Cancel()` |
| `examples/MessagingRegistration.cs` | Both services' bus registration: endpoint names, concurrency, retry |
| `examples/ConsumerTests.cs` | xUnit + Testcontainers: failure, duplicates, unknown order, end to end |
