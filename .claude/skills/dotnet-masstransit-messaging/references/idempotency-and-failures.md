# Idempotent consumers, retry, redelivery, error and skipped queues

Measured with MassTransit 8.5.12, RabbitMQ 3.13 and PostgreSQL 17 in containers (Nov 12, 2026), using
the code in `examples/`.

## Delivery is at least once

The same message arrives twice when a consumer crashes before the ack, the connection drops, a
publisher retries, or someone re-drives `_error`. Publishing the same event twice in a test, with the
default concurrency, ran both copies at the same moment: one won the unique index, the other got
`23505 duplicate key`, was retried, read the winner's marker and finished. No fault, stock decreased once.

## Dedupe by business key, with a unique index

```csharp
var processed = await db.ProcessedOrders.AsNoTracking().FirstOrDefaultAsync(x => x.OrderId == orderId, ct);
if (processed is not null)
{
    return new ReserveStockResult(processed.Outcome, processed.Failures);   // replay the outcome
}

// ... do the work, then in the same transaction:
db.ProcessedOrders.Add(new ProcessedOrder { OrderId = orderId, Outcome = outcome, Failures = failures });
await db.SaveChangesAsync(ct);   // unique index on OrderId
```

Rules:
- Key by what the business means: `OrderId`, `ShipmentId` + action. Not `MessageId`: a re-published
  event (or a second publish by a retrying HTTP handler) gets a new `MessageId`.
- The check is an optimization. The unique index is the guarantee. Write the marker in the same
  `SaveChanges` or transaction as the effect, so both commit or neither.
- On a duplicate-key error, either rethrow (the retry finds the marker) or catch it and treat it as
  "already done". Don't swallow other database errors.
- Record the outcome, not only "processed". A duplicate of a rejected request should produce the same
  answer (re-publish the failure event); a duplicate of a success does nothing.
- Natural idempotency is fine when it exists: "cancel" on an already cancelled shipment is a no-op, so
  the Shipments consumer needs no marker table, only a status check through the domain method.

## Shared counters: no read-modify-write

```csharp
var updated = await db.ProductStocks
    .Where(x => x.ProductName == product && x.AvailableQuantity >= quantity)
    .ExecuteUpdateAsync(s => s.SetProperty(x => x.AvailableQuantity, x => x.AvailableQuantity - quantity), ct);
if (updated == 0) { /* not enough stock now: business failure */ }
```

- Load, subtract, `SaveChanges` loses updates when two consumers handle different orders for the same
  product at once. Use a guarded `ExecuteUpdateAsync` or a concurrency token (`[Timestamp]`, Npgsql
  `xmin` via `IsRowVersion()`), and treat a conflict as transient (throw, retry).
- `ExecuteUpdateAsync` doesn't join `SaveChanges`. Wrap it and the marker insert in
  `Database.BeginTransactionAsync`. With `EnableRetryOnFailure`, run the transaction inside
  `Database.CreateExecutionStrategy().ExecuteAsync(...)`.

## Transient vs business failures

| Failure | Example | What the consumer does |
|---|---|---|
| Transient | database timeout, broker blip, deadlock, unique race | Throw. Retry handles it, then `_error` |
| Business | product unknown, not enough stock, shipment already delivered | Don't throw. Publish a result event, or log and return |
| Bad message | fails validation, can never succeed | Don't retry: `Ignore<T>` in the retry policy, or log and return |
| Nothing to do | already cancelled, order unknown to this service | Log (Information or Warning) and return |

Throwing for a business failure makes MassTransit retry a message that will never succeed and then
park it in `_error`, where nobody expects business outcomes. Logging and returning hides the failure
from the service that is waiting for it. Publish an event when another service must react.

## Retry

```csharp
bus.AddConfigureEndpointsCallback((_, _, endpoint) => endpoint.UseMessageRetry(r =>
{
    r.Intervals(TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
    r.Ignore<ValidationException>();
    r.Ignore<ArgumentException>();
}));
```

- Retry runs in memory and keeps the message and a concurrency slot while it waits. Keep it short:
  seconds in total, not minutes. `Exponential(10, 5s, 60s, 5s)` holds each failing message for
  several minutes and blocks the endpoint when a dependency is down.
- Use either `Ignore<T>` or `Handle<T>` in one policy, not both (the docs call the mix unpredictable).
- Per endpoint (`AddConfigureEndpointsCallback`) keeps the filter order right when redelivery or other
  middleware are added later. A bus-level `cfg.UseMessageRetry` also works; don't configure both.
- Don't retry the same thing in two layers (an HTTP client with its own retries inside a consumer
  with message retry): 3 x 4 attempts per message.

## Redelivery (second-level retry)

For outages longer than the retry window, delayed redelivery puts the message back on the queue later
and frees the slot:

```csharp
endpoint.UseDelayedRedelivery(r => r.Intervals(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)));
endpoint.UseMessageRetry(r => r.Intervals(TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1)));
```

- On RabbitMQ, `UseDelayedRedelivery` needs the `rabbitmq_delayed_message_exchange` plugin. The
  `rabbitmq:3-management` image does not include it (plugin list checked Nov 12, 2026). Without the
  plugin, don't add redelivery: rely on short retry plus `_error` and a re-drive.
- `UseQueueBasedDelayedRedelivery` (no plugin) exists only in v9; it is not in 8.5.12.
- Azure Service Bus supports scheduled delivery natively.

## `_error` and `_skipped`

- After the last retry, the message moves to `<queue>_error` with headers such as
  `MT-Fault-ExceptionType`, `MT-Fault-Message` and `MT-Fault-StackTrace`, and MassTransit publishes
  `Fault<T>`.
- A message whose type no consumer on that endpoint handles moves to `<queue>_skipped`. Usual cause: a
  consumer was removed or renamed but the binding stayed.
- Both need an owner: an alert on queue depth, and a re-drive plan (move messages back with the
  RabbitMQ shovel or management UI once the cause is fixed). Re-driven messages are duplicates by
  definition, so the consumer must be idempotent before you re-drive anything.
- `Fault<T>` consumers are for reacting to a failure in code (notify, compensate). Don't use them to
  hide the `_error` queue.
