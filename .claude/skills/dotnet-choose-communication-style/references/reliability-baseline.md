# Reliability baseline for async edges

Every async edge, in production, will deliver duplicates, deliver out of order, occasionally lose or
poison a message, and fall behind. The baseline below is a requirement for every async edge, written
into the ADR. It is not a menu.

This file states requirements and risks. It contains no outbox or consumer code on purpose: building
them is a separate task.

## 1. Dual writes

A dual write is a handler that writes its database and then talks to the broker as two separate
operations. The broker is not part of the database transaction, so one can happen without the other.

| Order in the handler | Failure between the two | Result |
|---|---|---|
| Save, then publish | Crash, deploy, timeout or broker unreachable after commit | Data exists, the event never goes out. No error anywhere. |
| Publish, then save | Save fails (constraint, deadlock, crash) | Consumers act on data that never existed |
| Publish inside an open DB transaction | Commit fails after the publish | Same as publish-then-save |

Wrapping both in `try/catch`, retrying the publish, or "publishing right after commit" does not close
the gap. The process can stop between any two lines.

How to find dual writes in .NET code:
- A handler with `SaveChangesAsync` / `InsertOneAsync` / `CommitAsync` followed by
  `IPublishEndpoint.Publish`, `Send`, `ServiceBusSender.SendMessageAsync`, `IProducer.ProduceAsync`,
  `IMessageBus.PublishAsync`, or a RabbitMQ `BasicPublishAsync`.
- No outbox in the bus registration: MassTransit without `AddEntityFrameworkOutbox` /
  `AddMongoDbOutbox` (and `UseBusOutbox`), Wolverine without durable outbox persistence, no outbox
  table with a relay.
- The same pattern in event handlers that publish further events.

How to state the risk in the ADR (adapt the nouns):

> `CreateShipment.Handler.cs` saves the shipment and then publishes `ShipmentCreated` as two
> operations. If the process stops between them, the shipment exists with no carrier booking, no stock
> decrease and no loyalty points, and nothing logs an error. Required: publish through an outbox before
> adding consumers that move money or stock.

## 2. The outbox requirement

What it means: the message is written to an outbox table in the same database transaction as the
state change. A relay reads the table and publishes, at least once, and marks the row sent.

Consequences to write into the ADR:
- Delivery becomes at-least-once. Duplicates downstream are guaranteed, so idempotent consumers are
  the other half of the same requirement.
- Publishing gets a small delay (the relay's polling or notification interval).
- "What happens if the relay is down for an hour?" Answer: events are delayed, nothing is lost, and the
  lag alert fires.

Ways to meet it, to pick in the implementation task (named here, not built here): a library outbox
(MassTransit's transactional outbox for EF Core or MongoDB, Wolverine's durable outbox), a hand-written
outbox table plus a background relay, or change data capture from the database log. If the repo
already uses one of these, the requirement is "use it on every publish".

## 3. Idempotent consumers

At-least-once delivery means every consumer will see the same message twice: redelivery after a crash
before ack, a relay retry, a producer retry. Pick the dedup approach per edge:

| Approach | How | Good for |
|---|---|---|
| Natural idempotency | The operation gives the same result when repeated (set status to Delivered if version is older) | Status updates, upserts, projections |
| Unique business key | A unique index on the business key (ShipmentId in the loyalty ledger) inside the consumer's transaction; a duplicate insert fails and the message is acknowledged as already handled | Effects with money or stock |
| Inbox | A processed-message table keyed by message id, written in the same transaction as the state change | Generic dedup of redeliveries |

Rules:
- Dedup state lives inside the consumer's own transaction. A Redis "seen" set written after commit has
  the dual-write problem in reverse.
- Check-then-insert (`AnyAsync`, then `Add`, then `SaveChangesAsync`) without a unique index is a race:
  two concurrent deliveries both see "not processed". Back it with a unique constraint.
- Message ids catch redeliveries. They don't catch a producer that ran twice and sent two messages
  with different ids. Effects with money need a business key.
- Broker deduplication windows are finite (minutes to days). A consumer that relies only on them is one
  long outage away from processing old duplicates.
- Side effects outside the database (email, partner API) can't share the transaction. Use the
  provider's idempotency key if it has one, or record the attempt with a status and choose
  at-most-once or at-least-once explicitly per effect.

**The delivered-twice test.** For each consumer, an integration test delivers the same message twice
and asserts the state changed once (one ledger row, one stock decrease, one email recorded). For
business-key dedup, add a second test with two different message ids and the same business key. If the
test doesn't exist, the "exactly-once" claim is a hope, not a property. Writing these tests:
dotnet-write-integration-tests.

## 4. Five failure classes, with budgets

For every async edge, fill one row per class. Every "can't happen" must name the mechanism that
prevents it. A blank cell is a decision left to a future incident.

Example: `ShipmentStatusChanged (Delivered)` → Loyalty grants points.

| Failure | Can it happen here? | Business impact | Budget | Design response |
|---|---|---|---|---|
| Duplicate | Yes: redelivery after a consumer restart | Double points = money | 0 duplicate grants, ever | Unique index on ShipmentId in the points ledger |
| Reordering | Yes: retries and parallel consumers | Points for a shipment later cancelled | Converge within 1 h | Consumer checks the event version; a cancel after grant reverses points |
| Loss | Yes, today: save-then-publish in Shipments | Customer never gets points; nobody notices | 0 lost; detect within 24 h | Outbox in Shipments; nightly reconciliation of delivered shipments vs ledger |
| Poison | Yes: unknown customer id | Message retried forever or dropped | Parked after 5 tries, owner paged within 15 min | DLQ with alert, runbook, replay tool |
| Lag | Yes: a backlog after an outage | Points show late in the app | p99 1 h; banner past 4 h | Lag metric and alert; scale consumers |

Budgets are per edge. A payment ledger tolerates hours of lag and zero duplicates; an activity feed
tolerates brief duplicates but only a minute of lag. One system-wide "reliability standard" is wrong
for both.

## 5. Poison messages and DLQs

- Retry transient failures (database timeout, broker hiccup) with a bounded immediate retry plus
  delayed redelivery. Then move the message to a dead-letter or error queue.
- A business rejection (unknown carrier, insufficient stock) is not transient: retrying won't change
  it. It is also not something to log and drop. Publish a failure event the owning team reacts to, or
  park the message where a person will look.
- Every DLQ has an owner, an alert on depth (above 0 for money and stock edges), a runbook, and a way
  to replay after a fix. A DLQ nobody watches is a slow loss.

## 6. Ordering

- Competing consumers and retries break ordering, even on brokers that keep order per queue.
- Status events need a version or sequence per aggregate. Consumers ignore an event older than the
  state they already hold (`Delivered` arriving before `InTransit` must not move the status back).
- If strict per-key order matters at high volume, a partitioned log (Kafka, Event Hubs) with the
  aggregate id as the key gives it. With queues, design for out-of-order instead.

## 7. Staleness budgets

Every flow that crosses an async edge shows data of some age. Write down how old is acceptable.

- **A number per flow.** "Real-time" is not a requirement; it's the absence of one. Attach costs:
  sub-second across services means sync fan-in or heavy streaming; 60 seconds is a projection you
  already know how to build. Most "real-time" requests settle between 30 seconds and 5 minutes.
- **A monitor.** Measure end to end: event `OccurredAt` to "applied in the read model", at p99. Queue
  depth alone misses slow consumers and a stalled relay. Alert at the budget, to the consumer's owner.
- **Breach behavior.** Past the budget, the UI says so ("data delayed, last updated 14:32"), support has
  a playbook, and the owning team has a lever (scale consumers, pause a backfill).
- **Read-your-writes without making the edge sync.** Return the created resource in the HTTP response,
  read the user's own data from the owning service, or use optimistic UI. Don't let "make everything
  read-your-writes to be safe" re-synchronize the system.

Different transitions can have different budgets: "in transit" updates can lag 90 seconds, while
"delivered" lagging past 5 minutes produces "where is my parcel" calls.

## 8. Checklist per service

Check at design review and again before production:

- [ ] Every state-changing publish goes through an outbox in the producer's transaction. No dual writes.
- [ ] Every consumer has a delivered-twice test in CI.
- [ ] Dedup state is inside the consumer's transaction, keyed on a business key where money or stock
      moves.
- [ ] Poison handling and the DLQ are wired, alerted and owned.
- [ ] Business rejections become failure events, not log lines.
- [ ] Each async flow has a staleness budget, an end-to-end lag metric and an alert.
- [ ] The team can answer "what happens if the relay or the broker is down for an hour?"
